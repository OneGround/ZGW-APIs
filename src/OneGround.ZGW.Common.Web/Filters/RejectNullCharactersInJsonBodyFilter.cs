using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Net.Http.Headers;
using Newtonsoft.Json;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.Web.Services;

namespace OneGround.ZGW.Common.Web.Filters;

/// <summary>
/// Rejects JSON request bodies that contain a null character (U+0000) in any string value or property name.
/// PostgreSQL text columns cannot store U+0000 (SQLSTATE 22021), so without this check such input passes validation
/// and fails on save with a 500. Runs as a resource filter, before model binding, so it covers typed DTOs and
/// <c>JObject</c> (PATCH) bodies alike.
/// </summary>
public partial class RejectNullCharactersInJsonBodyFilter : IAsyncResourceFilter
{
    private const string Reason = "Value contains a null character (\\u0000), which is not allowed.";

    private readonly IErrorResponseBuilder _errorResponseBuilder;

    public RejectNullCharactersInJsonBodyFilter(IErrorResponseBuilder errorResponseBuilder)
    {
        _errorResponseBuilder = errorResponseBuilder;
    }

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var request = context.HttpContext.Request;

        if (!IsJson(request.ContentType))
        {
            await next();
            return;
        }

        // Enable buffering so the body can be read here and again by model binding
        request.EnableBuffering();

        List<ValidationError> errors;
        try
        {
            // Cheap byte scan first, so large bodies (e.g. base64 inhoud) are only parsed into strings when they may hold a null character
            var mayContainNullCharacter = await MayContainNullCharacterAsync(request.Body);
            request.Body.Position = 0;
            errors = mayContainNullCharacter ? await FindNullCharactersAsync(request.Body) : [];
        }
        finally
        {
            request.Body.Position = 0;
        }

        if (errors.Count > 0)
        {
            context.Result = _errorResponseBuilder.BadRequest(errors);
            return;
        }

        await next();
    }

    /// <summary>
    /// Scans the raw bytes for a literal NUL byte or the escape sequence <c>\u0000</c>, without materialising string values.
    /// May report false positives (e.g. an escaped backslash followed by <c>u0000</c>, or UTF-16 input); the JSON parse then decides.
    /// </summary>
    private static async Task<bool> MayContainNullCharacterAsync(Stream body)
    {
        var escapedNullCharacter = "\\u0000"u8.ToArray();
        var buffer = ArrayPool<byte>.Shared.Rent(81920);
        try
        {
            var carry = 0;
            int read;
            while ((read = await body.ReadAsync(buffer.AsMemory(carry, buffer.Length - carry))) > 0)
            {
                var chunk = buffer.AsSpan(0, carry + read);
                if (chunk.Contains((byte)0) || chunk.IndexOf(escapedNullCharacter) >= 0)
                    return true;

                // Keep the tail so an escape sequence split across two reads is still found
                carry = Math.Min(escapedNullCharacter.Length - 1, chunk.Length);
                chunk[^carry..].CopyTo(buffer);
            }

            return false;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static async Task<List<ValidationError>> FindNullCharactersAsync(Stream body)
    {
        var errors = new List<ValidationError>();
        var objectPaths = new Stack<string>();

        using var streamReader = new StreamReader(body, leaveOpen: true);
        using var jsonReader = new JsonTextReader(streamReader) { DateParseHandling = DateParseHandling.None };

        try
        {
            while (await jsonReader.ReadAsync())
            {
                switch (jsonReader.TokenType)
                {
                    case JsonToken.StartObject:
                        objectPaths.Push(jsonReader.Path);
                        break;
                    case JsonToken.EndObject:
                        objectPaths.Pop();
                        break;
                    case JsonToken.PropertyName when ContainsNullCharacter(jsonReader.Value):
                        // The property's own path would carry the null character; report the object holding it instead
                        errors.Add(new ValidationError(ToZgwFieldName(objectPaths.Peek()), ErrorCode.Invalid, Reason));
                        break;
                    // A value under an already reported property name is skipped: its path contains the null character too
                    case JsonToken.String when ContainsNullCharacter(jsonReader.Value) && !jsonReader.Path.Contains('\0'):
                        errors.Add(new ValidationError(ToZgwFieldName(jsonReader.Path), ErrorCode.Invalid, Reason));
                        break;
                }
            }
        }
        catch (JsonReaderException)
        {
            // Malformed JSON is reported by model binding; only report what was found up to this point.
        }

        return errors;
    }

    private static bool IsJson(string contentType)
    {
        if (!MediaTypeHeaderValue.TryParse(contentType, out var mediaType))
            return false;

        // Same media types the Newtonsoft JSON input formatter binds
        return mediaType.MediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase)
            || mediaType.MediaType.Equals("text/json", StringComparison.OrdinalIgnoreCase)
            || mediaType.Suffix.Equals("json", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsNullCharacter(object tokenValue) => tokenValue is string value && value.Contains('\0');

    private static string ToZgwFieldName(string path) => path.Length == 0 ? "nonFieldErrors" : ArrayIndex().Replace(path, ".$1").TrimStart('.');

    [GeneratedRegex(@"\[(\d+)\]")]
    private static partial Regex ArrayIndex();
}
