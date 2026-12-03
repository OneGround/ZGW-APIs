using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NodaTime.Text;
using OneGround.ZGW.Catalogi.Contracts.v1._4.Responses;
using OneGround.ZGW.Catalogi.DataModel;
using OneGround.ZGW.Catalogi.Web.BusinessRules;
using OneGround.ZGW.Catalogi.Web.Extensions;
using OneGround.ZGW.Common.Caching;
using OneGround.ZGW.Common.Constants;
using OneGround.ZGW.Common.Contracts.v1;
using OneGround.ZGW.Common.DataModel;
using OneGround.ZGW.Common.Extensions;
using OneGround.ZGW.Common.Handlers;
using OneGround.ZGW.Common.Web;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.Common.Web.Services.AuditTrail;
using OneGround.ZGW.Common.Web.Services.UriServices;
using OneGround.ZGW.Referentielijsten.ServiceAgent;

namespace OneGround.ZGW.Catalogi.Web.Handlers.v1._4;

public class UpdateResultaatTypeCommandHandler
    : CatalogiBaseHandler<UpdateResultaatTypeCommandHandler>,
        IRequestHandler<UpdateResultaatTypeCommand, CommandResult<ResultaatType>>
{
    private readonly ZtcDbContext _context;
    private readonly IConceptBusinessRule _conceptBusinessRule;
    private readonly IResultaatTypeBusinessRuleService _resultaatTypeBusinessRuleService;
    private readonly IEntityUpdater<ResultaatType> _entityUpdater;
    private readonly IReferentielijstenServiceAgent _referentielijstenServiceAgent;
    private readonly ICacheInvalidator _cacheInvalidator;
    private readonly IAuditTrailFactory _auditTrailFactory;

    public UpdateResultaatTypeCommandHandler(
        ILogger<UpdateResultaatTypeCommandHandler> logger,
        IConfiguration configuration,
        ZtcDbContext context,
        IEntityUriService uriService,
        IConceptBusinessRule conceptBusinessRule,
        IResultaatTypeBusinessRuleService resultaatTypeBusinessRuleService,
        IEntityUpdater<ResultaatType> entityUpdater,
        IReferentielijstenServiceAgent referentielijstenServiceAgent,
        IAuthorizationContextAccessor authorizationContextAccessor,
        ICacheInvalidator cacheInvalidator,
        IAuditTrailFactory auditTrailFactory
    )
        : base(logger, configuration, uriService, authorizationContextAccessor)
    {
        _context = context;
        _conceptBusinessRule = conceptBusinessRule;
        _resultaatTypeBusinessRuleService = resultaatTypeBusinessRuleService;
        _entityUpdater = entityUpdater;
        _referentielijstenServiceAgent = referentielijstenServiceAgent;
        _cacheInvalidator = cacheInvalidator;
        _auditTrailFactory = auditTrailFactory;
    }

    public async Task<CommandResult<ResultaatType>> Handle(UpdateResultaatTypeCommand request, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Get ResultType {Id}....", request.Id);

        var rsinFilter = GetRsinFilterPredicate<ResultaatType>(b => b.ZaakType.Catalogus.Owner == _rsin);

        var resultType = await _context
            .ResultaatTypen.Where(rsinFilter)
            .Include(s => s.ZaakType)
                .ThenInclude(s => s.Catalogus)
            .Include(s => s.ResultaatTypeBesluitTypen)
            .Include(s => s.ResultaatTypeInformatieObjectTypen)
            .Include(s => s.BronDatumArchiefProcedure)
            .SingleOrDefaultAsync(z => z.Id == request.Id, cancellationToken);

        if (resultType == null)
        {
            return new CommandResult<ResultaatType>(null, CommandStatus.NotFound);
        }

        var errors = new List<ValidationError>();

        if (!_conceptBusinessRule.ValidateConceptZaakType(resultType.ZaakType, errors))
        {
            return new CommandResult<ResultaatType>(null, CommandStatus.ValidationError, errors.ToArray());
        }

        var zaakTypeRsinFilter = GetRsinFilterPredicate<ZaakType>(b => b.Catalogus.Owner == _rsin);

        var zaakTypeId = _uriService.GetId(request.ZaakType);
        var zaakType = await _context
            .ZaakTypen.Include(z => z.Catalogus)
            .Where(zaakTypeRsinFilter)
            .SingleOrDefaultAsync(z => z.Id == zaakTypeId, cancellationToken);

        if (zaakType == null)
        {
            errors.Add(new ValidationError("zaaktype", ErrorCode.Invalid, $"ZaakType {request.ZaakType} is onbekend."));
            return new CommandResult<ResultaatType>(null, CommandStatus.ValidationError, errors.ToArray());
        }

        if (!_conceptBusinessRule.ValidateConceptZaakType(zaakType, errors))
        {
            return new CommandResult<ResultaatType>(null, CommandStatus.ValidationError, errors.ToArray());
        }

        var resultaat = await _referentielijstenServiceAgent.GetResultaatByUrl(request.ResultaatType.SelectieLijstKlasse);
        if (!resultaat.Success)
        {
            var error = new ValidationError("selectielijstklasse", ErrorCode.InvalidResource, resultaat.Error.Title);
            return new CommandResult<ResultaatType>(null, CommandStatus.ValidationError, error);
        }

        var resultaatTypeOmschrijving = await _referentielijstenServiceAgent.GetResultaatTypeOmschrijvingByUrlAsync(
            request.ResultaatType.ResultaatTypeOmschrijving
        );
        if (!resultaatTypeOmschrijving.Success)
        {
            var error = new ValidationError("resultaattypeomschrijving", ErrorCode.InvalidResource, resultaatTypeOmschrijving.Error.Title);
            return new CommandResult<ResultaatType>(null, CommandStatus.ValidationError, error);
        }

        if (!resultType.ArchiefNominatie.HasValue)
        {
            if (Enum.TryParse<ArchiefNominatie>(resultaat.Response.Waardering.ToString(), out var archiefNominatie))
            {
                resultType.ArchiefNominatie = archiefNominatie;
            }
        }

        if (resultType.ArchiefActieTermijn == null && resultaat.Response.BewaarTermijn != null)
        {
            resultType.ArchiefActieTermijn = PeriodPattern.NormalizingIso.Parse(resultaat.Response.BewaarTermijn).Value;
        }

        await _resultaatTypeBusinessRuleService.ValidateUpdateAsync(request.ResultaatType, zaakType, resultaat.Response, errors);

        if (errors.Count != 0)
        {
            return new CommandResult<ResultaatType>(null, CommandStatus.ValidationError, errors.ToArray());
        }

        _logger.LogDebug("Updating ResultaatType {Id}....", resultType.Id);

        using (var audittrail = _auditTrailFactory.Create(AuditTrailOptions, legacy: false))
        {
            audittrail.SetOld<ResultaatTypeResponseDto>(resultType);

            if (zaakType.Id != resultType.ZaakTypeId)
            {
                await _cacheInvalidator.InvalidateAsync(resultType.ZaakType);

                resultType.ZaakType = zaakType;
                resultType.ZaakTypeId = zaakType.Id;
                resultType.Owner = resultType.ZaakType.Owner;
            }

            await UpdateBesluitTypen(request, resultType, cancellationToken);
            await UpdateInformatieObjectTypen(request, resultType, cancellationToken);

            _entityUpdater.Update(request.ResultaatType, resultType, version: 1.4M);

            resultType.OmschrijvingGeneriek = resultaatTypeOmschrijving.Response.Omschrijving;

            if (resultType.BronDatumArchiefProcedure != null)
            {
                resultType.BronDatumArchiefProcedure.Owner = resultType.ZaakType.Owner;
            }

            audittrail.SetNew<ResultaatTypeResponseDto>(resultType);

            if (request.IsPartialUpdate)
            {
                await audittrail.PatchedAsync(resultType.ZaakType, resultType, cancellationToken);
            }
            else
            {
                await audittrail.UpdatedAsync(resultType.ZaakType, resultType, cancellationToken);
            }

            await _cacheInvalidator.InvalidateAsync(resultType.ZaakType);
            await _cacheInvalidator.InvalidateAsync(resultType);

            await _context.SaveChangesAsync(cancellationToken);
        }

        _logger.LogDebug("ResultType {Id} successfully updated.", resultType.Id);

        return new CommandResult<ResultaatType>(resultType, CommandStatus.OK);
    }

    private static AuditTrailOptions AuditTrailOptions => new AuditTrailOptions { Bron = ServiceRoleName.ZTC, Resource = "resultaattype" };

    private async Task UpdateBesluitTypen(UpdateResultaatTypeCommand request, ResultaatType resultaatType, CancellationToken cancellationToken)
    {
        // Get the old besluittype id's to invalidate cache later
        var now = DateOnly.FromDateTime(DateTime.Now.Date);

        // Note: runs in the database (restricted to the catalogus and the relations of this resultaatType), not over the whole table
        var oldKeys = resultaatType.ResultaatTypeBesluitTypen.Select(k => k.BesluitTypeOmschrijving).Distinct().ToList();
        var currentCatalogusId = resultaatType.ZaakType.CatalogusId;

        var invalidateBesluitTypeIds = await _context
            .BesluitTypen.Where(i => i.CatalogusId == currentCatalogusId)
            .Where(i => oldKeys.Contains(i.Omschrijving))
            .Where(i => now >= i.BeginGeldigheid)
            .Where(i => i.EindeGeldigheid == null || now <= i.EindeGeldigheid)
            .Select(i => i.Id)
            .Distinct()
            .ToListAsync(cancellationToken);

        var besluitTypeFilter = GetRsinFilterPredicate<BesluitType>(t => t.Catalogus.Owner == _rsin);
        var besluitTypen = new List<ResultaatTypeBesluitType>();

        foreach (var (besluitType, index) in (request.BesluitTypen ?? []).WithIndex())
        {
            var besluitTypenWithinGeldigheid = await _context
                .BesluitTypen.Include(b => b.Catalogus)
                .Where(besluitTypeFilter)
                .Where(b => b.CatalogusId == resultaatType.ZaakType.CatalogusId)
                .Where(b => b.Omschrijving == besluitType && now >= b.BeginGeldigheid && (b.EindeGeldigheid == null || now <= b.EindeGeldigheid))
                .ToListAsync(cancellationToken);

            if (besluitTypenWithinGeldigheid.Count == 0)
            {
                _logger.LogInformation(
                    "Waarschuwing: besluittypen.{index}.omschrijving. BesluitType {besluitType} is onbekend. Relatie wordt vastgelegd als soft-reference.",
                    index,
                    besluitType
                );

                // Note: No matching besluittype (yet) in this catalog; persist the relation as a soft reference on omschrijving.
                //   The BesluitType navigation is resolved later on read by
                //   GetResultaatTypeQueryHandler.ResolveZaakTypeBesluitTypeRelations once a matching besluittype exists within geldigheid.
                besluitTypen.AddRangeUnique(
                    [
                        new ResultaatTypeBesluitType
                        {
                            ResultaatType = resultaatType,
                            BesluitTypeOmschrijving = besluitType,
                            Owner = resultaatType.Owner,
                        },
                    ],
                    (x, y) => x.BesluitTypeOmschrijving == y.BesluitTypeOmschrijving
                );

                continue;
            }

            besluitTypen.AddRangeUnique(
                besluitTypenWithinGeldigheid.Select(b => new ResultaatTypeBesluitType
                {
                    ResultaatType = resultaatType,
                    BesluitTypeOmschrijving = b.Omschrijving,
                    Owner = resultaatType.Owner,
                    BesluitType = b,
                }),
                (x, y) => x.BesluitTypeOmschrijving == y.BesluitTypeOmschrijving
            );
        }

        await _cacheInvalidator.InvalidateAsync(CacheEntity.BesluitType, invalidateBesluitTypeIds, resultaatType.Owner);

        resultaatType.ResultaatTypeBesluitTypen.Clear();

        _context.ResultaatTypeBesluitTypen.AddRange(besluitTypen);
    }

    private async Task UpdateInformatieObjectTypen(
        UpdateResultaatTypeCommand request,
        ResultaatType resultaatType,
        CancellationToken cancellationToken
    )
    {
        // Get the old informatieobjecttype id's to invalidate cache later
        var now = DateOnly.FromDateTime(DateTime.Now.Date);

        // Note: the query runs in the database (restricted to the omschrijvingen of this resultaattype and its catalogus), not over the whole table
        var oldOmschrijvingen = resultaatType.ResultaatTypeInformatieObjectTypen.Select(r => r.InformatieObjectTypeOmschrijving).Distinct().ToList();
        var currentCatalogusId = resultaatType.ZaakType.CatalogusId;

        var invalidateInformatieObjectTypeIds = await _context
            .InformatieObjectTypen.Where(i => i.CatalogusId == currentCatalogusId)
            .Where(i => oldOmschrijvingen.Contains(i.Omschrijving))
            .Where(i => now >= i.BeginGeldigheid)
            .Where(i => i.EindeGeldigheid == null || now <= i.EindeGeldigheid)
            .Select(i => i.Id)
            .ToListAsync(cancellationToken);

        var informatieObjectTypeFilter = GetRsinFilterPredicate<InformatieObjectType>(t => t.Catalogus.Owner == _rsin);
        var informatieObjectTypen = new List<ResultaatTypeInformatieObjectType>();

        foreach (var (informatieObjectType, index) in (request.InformatieObjectTypen ?? []).WithIndex())
        {
            var informatieObjectTypenWithinGeldigheid = await _context
                .InformatieObjectTypen.Include(i => i.Catalogus)
                .Where(informatieObjectTypeFilter)
                .Where(i => i.CatalogusId == resultaatType.ZaakType.CatalogusId)
                .Where(i =>
                    i.Omschrijving == informatieObjectType && now >= i.BeginGeldigheid && (i.EindeGeldigheid == null || now <= i.EindeGeldigheid)
                )
                .ToListAsync(cancellationToken);

            if (informatieObjectTypenWithinGeldigheid.Count == 0)
            {
                _logger.LogInformation(
                    "Waarschuwing: informatieobjecttypen.{index}.omschrijving. InformatieObjectType {informatieObjectType} is onbekend. Relatie wordt vastgelegd als soft-reference.",
                    index,
                    informatieObjectType
                );

                // Note: No matching informatieobjecttype (yet) in this catalog; persist the relation as a soft reference on omschrijving.
                //   The InformatieObjectType navigation is resolved later on read by
                //   GetResultaatTypeQueryHandler.ResolveResultaatTypeInformatieObjectTypeRelations once a matching informatieobjecttype exists within geldigheid.
                informatieObjectTypen.AddRangeUnique(
                    [
                        new ResultaatTypeInformatieObjectType
                        {
                            ResultaatType = resultaatType,
                            InformatieObjectTypeOmschrijving = informatieObjectType,
                            Owner = resultaatType.Owner,
                        },
                    ],
                    (x, y) => x.InformatieObjectTypeOmschrijving == y.InformatieObjectTypeOmschrijving
                );

                continue;
            }

            informatieObjectTypen.AddRangeUnique(
                informatieObjectTypenWithinGeldigheid.Select(i => new ResultaatTypeInformatieObjectType
                {
                    ResultaatType = resultaatType,
                    InformatieObjectTypeOmschrijving = i.Omschrijving,
                    Owner = resultaatType.Owner,
                    InformatieObjectType = i,
                }),
                (x, y) => x.InformatieObjectTypeOmschrijving == y.InformatieObjectTypeOmschrijving
            );
        }

        await _cacheInvalidator.InvalidateAsync(CacheEntity.InformatieObjectType, invalidateInformatieObjectTypeIds, resultaatType.Owner);

        resultaatType.ResultaatTypeInformatieObjectTypen.Clear();

        _context.ResultaatTypeInformatieObjectTypen.AddRange(informatieObjectTypen);
    }
}

public class UpdateResultaatTypeCommand : IRequest<CommandResult<ResultaatType>>
{
    public ResultaatType ResultaatType { get; internal set; }
    public Guid Id { get; internal set; }
    public string ZaakType { get; internal set; }
    public bool IsPartialUpdate { get; internal set; }
    public IEnumerable<string> BesluitTypen { get; internal set; }
    public IEnumerable<string> InformatieObjectTypen { get; internal set; }
}
