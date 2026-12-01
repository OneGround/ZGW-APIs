using OneGround.ZGW.Catalogi.Contracts.v1._4.Requests;

namespace OneGround.ZGW.Catalogi.Web.Contracts.v1._4;

public static class ZaakTypeRequestExtensions
{
    /// <summary>
    /// <c>versiedatum</c> is optional in the v1.4 request of a zaaktype (it is deprecated). A zaaktype always has one, and the version of a zaaktype begins
    /// when its geldigheid begins, so a missing versiedatum is the beginGeldigheid.
    /// </summary>
    public static ZaakTypeRequestDto ApplyDefaults(this ZaakTypeRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.VersieDatum))
        {
            request.VersieDatum = request.BeginGeldigheid;
        }

        return request;
    }
}
