using OneGround.ZGW.Catalogi.DataModel;
using OneGround.ZGW.Common.Web;

namespace OneGround.ZGW.Catalogi.Web.Handlers.v1.EntityUpdaters;

public class ZaakObjectTypeUpdater : IEntityUpdater<ZaakObjectType>
{
    public void Update(ZaakObjectType request, ZaakObjectType source, decimal version = 1.3M)
    {
        source.AnderObjectType = request.AnderObjectType;
        // Note: beginGeldigheid is optional in the v1.4 request (it is deprecated): a request without one keeps the beginGeldigheid it has (a valid one is never the default)
        if (request.BeginGeldigheid != default)
        {
            source.BeginGeldigheid = request.BeginGeldigheid;
        }
        source.EindeGeldigheid = request.EindeGeldigheid;
        source.BeginObject = request.BeginObject;
        source.EindeObject = request.EindeObject;
        source.ObjectType = request.ObjectType;
        source.RelatieOmschrijving = request.RelatieOmschrijving;

        // Note: Fields for v1.4 (check minimal version so it prevents from rewriting from older versions with default (null) values)
        if (version >= 1.4M)
        {
            // TODO: Reserved for later version(s)
        }
    }
}
