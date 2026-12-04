using System.Collections.Generic;
using System.Threading.Tasks;
using OneGround.ZGW.Catalogi.Contracts.v1._4.Responses;
using OneGround.ZGW.Common.Contracts.Extensions;
using OneGround.ZGW.Common.Web.Expands;
using OneGround.ZGW.Zaken.Contracts.v1._7.Responses;

namespace OneGround.ZGW.Zaken.Web.Expands.v1._7;

/// <summary>
/// Resolves "zaaktype.informatieobjecttypen" from the already-resolved "zaaktype" parent. Like <see cref="ZaakTypeStatusTypenResolver"/>,
/// <see cref="ZaakTypeResolver"/> asks ZTC to embed "informatieobjecttypen" whenever this path is requested, so they are already on the
/// resolved zaaktype -- no separate ZTC round-trip needed here.
/// </summary>
public class ZaakTypeInformatieObjectTypenResolver : IExpandResolver<ZaakResponseDto>
{
    public string Path => "zaaktype.informatieobjecttypen";
    public string Parent => "zaaktype";

    public Task<object> ResolveAsync(ZaakResponseDto entity, IReadOnlyDictionary<string, object> resolved, IReadOnlySet<string> requestedPaths)
    {
        if (resolved.TryGetValue(Parent, out var obj) && obj is ZaakTypeResponseDto zaaktype)
        {
            return Task.FromResult(zaaktype.GetExpand<List<InformatieObjectTypeResponseDto>>("informatieobjecttypen") as object);
        }

        return Task.FromResult<object>(null);
    }
}
