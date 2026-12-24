using System.Collections.Generic;
using OneGround.ZGW.Common.Web.Services;

namespace OneGround.ZGW.Documenten.Web.Controllers;

public static class Api
{
    public const string LatestVersion_1_5 = "1.5.0";
    public const string LatestVersion_1_7 = "1.7.0";
    public const string LatestVersion_1_8 = "1.8.0";
}

public class ApiMetaData : IApiMetaData
{
    public IEnumerable<string> SupportedVersions
    {
        get
        {
            yield return "1.5.0";
            yield return "1.7.0";
            yield return "1.8.0";
        }
    }
}
