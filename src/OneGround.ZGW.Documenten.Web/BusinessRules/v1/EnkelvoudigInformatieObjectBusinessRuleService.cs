using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OneGround.ZGW.Catalogi.ServiceAgent.v1._4;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.Exceptions;
using OneGround.ZGW.Common.Web.Helpers;
using OneGround.ZGW.Documenten.DataModel;
using OneGround.ZGW.Documenten.Web.Configuration;
using OneGround.ZGW.Documenten.Web.Services.FileValidation;

namespace OneGround.ZGW.Documenten.Web.BusinessRules.v1;

public interface IEnkelvoudigInformatieObjectBusinessRuleService
{
    Task<bool> ValidateAsync(
        EnkelvoudigInformatieObjectVersie enkelvoudigInformatieObjectVersie,
        Guid? existingEnkelvoudigInformatieObjectId,
        bool isPartialUpdate,
        decimal apiVersie,
        List<ValidationError> errors,
        CancellationToken cancellationToken = default
    );
}

public class EnkelvoudigInformatieObjectBusinessRuleService : IEnkelvoudigInformatieObjectBusinessRuleService
{
    private readonly ILogger<EnkelvoudigInformatieObjectBusinessRuleService> _logger;
    private readonly DrcDbContext _context;
    private readonly ICatalogiServiceAgent _catalogiServiceAgent;
    private readonly ApplicationConfiguration _applicationConfiguration;
    private readonly IFileValidationService _fileValidationService;

    public EnkelvoudigInformatieObjectBusinessRuleService(
        IConfiguration configuration,
        ILogger<EnkelvoudigInformatieObjectBusinessRuleService> logger,
        DrcDbContext context,
        ICatalogiServiceAgent catalogiServiceAgent,
        IFileValidationService fileValidationService
    )
    {
        _logger = logger;
        _context = context;
        _catalogiServiceAgent = catalogiServiceAgent;
        _fileValidationService = fileValidationService;

        _applicationConfiguration = configuration.GetSection("Application").Get<ApplicationConfiguration>();
    }

    public async Task<bool> ValidateAsync(
        EnkelvoudigInformatieObjectVersie enkelvoudigInformatieObjectVersie,
        Guid? existingEnkelvoudigInformatieObjectId,
        bool isPartialUpdate,
        decimal apiVersie,
        List<ValidationError> errors,
        CancellationToken cancellationToken = default
    )
    {
        /* Rule for 'identificatie' within 'owner' (organisatie)
          check 1: is equal to identificatie in one of the earlier versions of the same eio.

          If not:
            check 2: Identificatie in request does not exist for owner => Error reply (on check 2)
        */
        if (!string.IsNullOrEmpty(enkelvoudigInformatieObjectVersie.Identificatie))
        {
            //  check 1: is equal to identificatie in one of the earlier versions of the same eio.
            bool identificationMatchesCurrentEio = false;
            if (existingEnkelvoudigInformatieObjectId.HasValue)
            {
                identificationMatchesCurrentEio = await _context
                    .EnkelvoudigInformatieObjectVersies.AsNoTracking()
                    .AnyAsync(
                        z =>
                            z.Identificatie == enkelvoudigInformatieObjectVersie.Identificatie
                            && z.EnkelvoudigInformatieObjectId == existingEnkelvoudigInformatieObjectId.Value,
                        cancellationToken
                    );
            }

            // If identificatie matches current EIO, skip uniqueness check for other EIOs
            if (!identificationMatchesCurrentEio)
            {
                // check 2: Identificatie in request does not exist for owner
                bool existingEnkelvoudigInformatieObject = await _context
                    .EnkelvoudigInformatieObjectVersies.AsNoTracking()
                    .AnyAsync(
                        z =>
                            z.Identificatie == enkelvoudigInformatieObjectVersie.Identificatie
                            && z.Owner == enkelvoudigInformatieObjectVersie.Owner
                            && (
                                !existingEnkelvoudigInformatieObjectId.HasValue
                                || (existingEnkelvoudigInformatieObjectId != z.EnkelvoudigInformatieObjectId)
                            ),
                        cancellationToken
                    );

                if (existingEnkelvoudigInformatieObject)
                {
                    var error = new ValidationError("identificatie", ErrorCode.Unique, "Deze identificatie bestaat al voor deze organisatie.");

                    errors.Add(error);
                }
            }
        }

        bool indicatiePutGebruiksRechtenValidionError;

        if (existingEnkelvoudigInformatieObjectId.HasValue)
        {
            // Add a new version of an existing EnkelvoudigInformatieObject

            /*
            [B] UPDATE (= ADD NEW VERSION) SCENARIO - Er wordt gevalideerd op
                1. correcte lock waarde
                2. status NIET definitief
                3. (gewijzigd) informatieobjecttype is geldig (drc-001)
            */

            var existing = _context
                .EnkelvoudigInformatieObjectVersies.AsNoTracking()
                .Include(e => e.InformatieObject.GebruiksRechten)
                .Where(e => e.InformatieObject.Id == existingEnkelvoudigInformatieObjectId.Value)
                .OrderBy(e => e.Versie)
                .Last();

            // Note: Locken en unlocken van documenten (drc-009)
            if (!existing.InformatieObject.Locked)
            {
                var error = new ValidationError("status", ErrorCode.InvalidForReceived, "Een unlocked document mag niet bewerkt worden.");

                errors.Add(error);

                return false;
            }
            if (string.IsNullOrEmpty(enkelvoudigInformatieObjectVersie.InformatieObject.Lock))
            {
                ValidationError error;
                if (isPartialUpdate) // Note: To get Postman Tests get working
                {
                    error = new ValidationError("nonFieldErrors", ErrorCode.MissingLockId, "Dit is een verplicht veld.");
                }
                else
                {
                    error = new ValidationError("lock", ErrorCode.Required, "Dit is een verplicht veld.");
                }
                errors.Add(error);

                return false;
            }

            if (existing.InformatieObject.Lock != enkelvoudigInformatieObjectVersie.InformatieObject.Lock)
            {
                var error = new ValidationError("nonFieldErrors", ErrorCode.IncorrectLockId, "Incorrect lock ID.");

                errors.Add(error);

                return false;
            }

            // Note: To prevent creating a new version over an pending one (in case of multipart-upload) give an validation error. Multiplart: inhoud=null and Bestandsomvang is the size of complete document
            if (existing.Inhoud == null && existing.Bestandsomvang > 0)
            {
                // Pending multi-part upload on this/current version
                var error = new ValidationError(
                    "nonFieldErrors",
                    ErrorCode.UpdateNotAllowed,
                    "Op de huidige versie is de upload van bestandsdelen actief. Zorg dat deze eerst afgerond wordt."
                );

                errors.Add(error);

                return false;
            }

            // Note: Bijwerken van documenten (drc-010). Only the status check remains: the informatieobjecttype may be changed from now on
            if (_applicationConfiguration.IgnoreBusinessRuleDrc010)
            {
                _logger.LogDebug("Warning: Business-rule DRC-010 is disabled.");
            }
            else
            {
                // De status NIET definitief is
                if (existing.Status == Status.definitief)
                {
                    var error = new ValidationError(
                        "nonFieldErrors",
                        ErrorCode.UpdateNotAllowed,
                        "Een definitief document mag niet gewijzigd worden."
                    );

                    errors.Add(error);
                }
            }

            // Note: The informatieobjecttype may be changed when adding a new version (drc-010 no longer forbids it), so validate the (new) type like on create (drc-001)
            // TODO: Remove the fallback to InformatieObject.LatestInformatieObjectType when the database is fully migrated (versie.InformatieObjectType is always filled)
            var existingInformatieObjectType = (existing.InformatieObjectType ?? existing.InformatieObject.LatestInformatieObjectType)?.TrimEnd('/');
            if (enkelvoudigInformatieObjectVersie.InformatieObjectType != existingInformatieObjectType)
            {
                // Note: The informatieobjecttype may NOT be changed to one from another catalogus
                await ValidateInformatieObjectTypeAsync(
                    enkelvoudigInformatieObjectVersie.InformatieObjectType,
                    errors,
                    // Note: Documents without a (known) catalogus can not be compared, so skip the same-catalogus check for those
                    existing.InformatieObject.CatalogusId == Guid.Empty
                        ? null
                        : existing.InformatieObject.CatalogusId
                );
            }

            indicatiePutGebruiksRechtenValidionError =
                existing.InformatieObject.GebruiksRechten.Count == 0
                && enkelvoudigInformatieObjectVersie.InformatieObject.IndicatieGebruiksrecht.HasValue
                && enkelvoudigInformatieObjectVersie.InformatieObject.IndicatieGebruiksrecht.Value;

            if (
                existing.InformatieObject.GebruiksRechten.Count != 0
                && (
                    enkelvoudigInformatieObjectVersie.InformatieObject.IndicatieGebruiksrecht == null
                    || !enkelvoudigInformatieObjectVersie.InformatieObject.IndicatieGebruiksrecht.Value
                )
            )
            {
                var error = new ValidationError(
                    "indicatieGebruiksrecht",
                    ErrorCode.MissingGebruiksRechten,
                    "De indicatie kan niet weggehaald worden of ongespecifieerd zijn als er Gebruiksrechten gedefinieerd zijn."
                );

                errors.Add(error);
            }
        }
        else
        {
            // Add initial (new) EnkelvoudigInformatieObject

            indicatiePutGebruiksRechtenValidionError =
                enkelvoudigInformatieObjectVersie.InformatieObject.IndicatieGebruiksrecht.HasValue
                && enkelvoudigInformatieObjectVersie.InformatieObject.IndicatieGebruiksrecht.Value;

            /*
            [A] ADD SCENARIO - Er wordt gevalideerd op
                1. geldigheid informatieobjecttype URL - de resource moet opgevraagd kunnen worden uit de catalogi API en de vorm van een INFORMATIEOBJECTTYPE hebben.
                2. publicatie informatieobjecttype -concept moet false zijn
            */

            // Note: Valideren informatieobjecttype op de EnkelvoudigInformatieObject - resource(drc - 001)
            await ValidateInformatieObjectTypeAsync(enkelvoudigInformatieObjectVersie.InformatieObjectType, errors);
        }

        if (indicatiePutGebruiksRechtenValidionError)
        {
            var error = new ValidationError(
                "indicatieGebruiksrecht",
                ErrorCode.MissingGebruiksRechten,
                "De indicatie moet op 'ja' gezet worden door 'gebruiksrechten' aan te maken, dit kan niet direct op deze resource."
            );

            errors.Add(error);
        }

        ValidateFile(enkelvoudigInformatieObjectVersie, errors);

        // Note: Statuswijzigingen van informatieobjecten (drc-005). Updated: only older versions than 1.5!
        if (
            apiVersie < 1.5M
            && enkelvoudigInformatieObjectVersie.OntvangstDatum.HasValue
            && (
                enkelvoudigInformatieObjectVersie.Status == Status.in_bewerking || enkelvoudigInformatieObjectVersie.Status == Status.ter_vaststelling
            )
        )
        {
            var error = new ValidationError(
                "status",
                ErrorCode.InvalidForReceived,
                "De statuswaarden 'in_bewerking' en 'ter_vaststelling' zijn niet van toepassing op ontvangen documenten."
            );

            errors.Add(error);
        }

        return errors.Count == 0;
    }

    private async Task<bool> ValidateInformatieObjectTypeAsync(
        string informatieObjectType,
        List<ValidationError> errors,
        Guid? existingCatalogusId = null
    )
    {
        // Note: Valideren informatieobjecttype op de EnkelvoudigInformatieObject-resource (drc-001)

        var result = await _catalogiServiceAgent.GetInformatieObjectTypeByUrlAsync(informatieObjectType);
        if (!result.Success)
        {
            errors.Add(new ValidationError("informatieobjecttype", result.Error.Code, result.Error.Title));
        }
        else
        {
            if (result.Response.Concept)
            {
                string error = $"De URL {informatieObjectType} heeft als status Concept.";

                errors.Add(new ValidationError("informatieobjecttype", ErrorCode.NotPublished, error));
            }

            var now = DateTime.UtcNow;
            if (!DateTime.TryParse(result.Response.BeginGeldigheid, out var beginGeldigheid))
            {
                beginGeldigheid = DateTime.MinValue;
            }

            DateTime? eindeGeldigheid = null;
            if (!string.IsNullOrEmpty(result.Response.EindeGeldigheid) && DateTime.TryParse(result.Response.EindeGeldigheid, out var datetime))
            {
                eindeGeldigheid = datetime;
            }
            if (now < beginGeldigheid || (eindeGeldigheid.HasValue && now > eindeGeldigheid.Value))
            {
                string error = $"De URL {informatieObjectType} valt buiten de geldigheidsperiode.";

                errors.Add(new ValidationError("informatieobjecttype", ErrorCode.Invalid, error));
            }

            // Business rule: the informatieobjecttype of an existing informatieobject may NOT be changed to one from another catalogus
            if (existingCatalogusId.HasValue && UriHelper.GetResourceId(result.Response.Catalogus) != existingCatalogusId.Value)
            {
                errors.Add(
                    new ValidationError(
                        "informatieobjecttype",
                        ErrorCode.UpdateNotAllowed,
                        "Het informatieobjecttype mag niet gewijzigd worden naar een informatieobjecttype uit een andere catalogus."
                    )
                );
            }
        }

        return errors.Count == 0;
    }

    private void ValidateFile(EnkelvoudigInformatieObjectVersie enkelvoudigInformatieObjectVersie, List<ValidationError> errors)
    {
        if (string.IsNullOrEmpty(enkelvoudigInformatieObjectVersie.Inhoud))
            return;

        try
        {
            _fileValidationService.Validate(enkelvoudigInformatieObjectVersie.Bestandsnaam);
        }
        catch (OneGroundException)
        {
            var error = new ValidationError(
                "bestandsnaam",
                ErrorCode.Invalid,
                "Het document is geweigerd omdat het type van het bestand niet is toegestaan."
            );

            errors.Add(error);
        }
    }
}
