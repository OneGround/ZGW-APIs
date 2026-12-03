using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OneGround.ZGW.Catalogi.DataModel;
using OneGround.ZGW.Catalogi.Web.Extensions;
using OneGround.ZGW.Common.Handlers;
using OneGround.ZGW.Common.Web.Authorization;
using OneGround.ZGW.Common.Web.Models;
using OneGround.ZGW.Common.Web.Services.UriServices;
using OneGround.ZGW.DataAccess;

namespace OneGround.ZGW.Catalogi.Web.Handlers.v1._4;

class GetAllResultaatTypenQueryHandler
    : CatalogiBaseHandler<GetAllResultaatTypenQueryHandler>,
        IRequestHandler<GetAllResultaatTypenQuery, QueryResult<PagedResult<ResultaatType>>>
{
    private readonly ZtcDbContext _context;

    public GetAllResultaatTypenQueryHandler(
        ILogger<GetAllResultaatTypenQueryHandler> logger,
        IConfiguration configuration,
        IEntityUriService uriService,
        ZtcDbContext context,
        IAuthorizationContextAccessor authorizationContextAccessor
    )
        : base(logger, configuration, uriService, authorizationContextAccessor)
    {
        _context = context;
    }

    public async Task<QueryResult<PagedResult<ResultaatType>>> Handle(GetAllResultaatTypenQuery request, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Get all ResultTypen....");

        var rsinFilter = GetRsinFilterPredicate<ResultaatType>(b => b.ZaakType.Catalogus.Owner == _rsin);

        var query = _context.ResultaatTypen.AsNoTracking().Where(rsinFilter).Where(request.GetAllResultaatTypenFilter);

        int totalCount = await query.CountAsync(cancellationToken);

        var pagedResult = await query
            .AsSplitQuery()
            .Include(s => s.ZaakType.Catalogus)
            .Include(s => s.BronDatumArchiefProcedure)
            .Include(s => s.ResultaatTypeBesluitTypen)
            .Include(s => s.ResultaatTypeInformatieObjectTypen)
            .OrderBy(s => s.Id)
            .Skip(request.Pagination.Size * (request.Pagination.Page - 1))
            .Take(request.Pagination.Size)
            .ToListAsync(cancellationToken);

        var datumGeldigheid = request.GetAllResultaatTypenFilter.DatumGeldigheid.GetValueOrDefault(DateOnly.FromDateTime(DateTime.Today));

        // Resolve soft Resultaattype-BesluitType relations with the current version within geldigheid
        await ResolveResultaatTypeBesluitTypeRelations(rsinFilter, pagedResult, datumGeldigheid, cancellationToken);

        // Resolve soft Resultaattype-InformatieObjectType relations with the current version within geldigheid
        await ResolveResultaatTypeInformatieObjectTypeRelations(rsinFilter, pagedResult, datumGeldigheid, cancellationToken);

        var result = new PagedResult<ResultaatType> { PageResult = pagedResult, Count = totalCount };

        return new QueryResult<PagedResult<ResultaatType>>(result, QueryStatus.OK);
    }

    private async Task ResolveResultaatTypeBesluitTypeRelations(
        Expression<Func<ResultaatType, bool>> rsinFilter,
        List<ResultaatType> pagedResult,
        DateOnly datumGeldigheid,
        CancellationToken cancellationToken
    )
    {
        var pageIds = pagedResult.Select(r => r.Id).ToList();

        // Build lookup resultaattype-besluittypen [M:N] soft JOIN between besluittype.omschrijving within besluittype.geldigheid
        var resultaattypeBesluitTypenLookup = (
            await _context
                .ResultaatTypen.AsNoTracking()
                .Where(rsinFilter)
                .Where(r => pageIds.Contains(r.Id))
                .Join(
                    _context.ResultaatTypeBesluitTypen,
                    o => o.Id,
                    i => i.ResultaatTypeId,
                    (z, a) => new { ResultaatType = z, a.BesluitTypeOmschrijving }
                )
                .Join(
                    _context.BesluitTypen.Where(b => !b.Concept),
                    k => k.BesluitTypeOmschrijving,
                    i => i.Omschrijving,
                    (z, b) => new { ResultaatType = z, BesluitType = b }
                )
                .Where(b => b.ResultaatType.ResultaatType.ZaakType.CatalogusId == b.BesluitType.CatalogusId)
                .Where(b =>
                    datumGeldigheid >= b.BesluitType.BeginGeldigheid
                    && (b.BesluitType.EindeGeldigheid == null || datumGeldigheid <= b.BesluitType.EindeGeldigheid)
                )
                .Select(k => new { ResultaatTypeId = k.ResultaatType.ResultaatType.Id, k.BesluitType })
                .ToListAsync(cancellationToken)
        ).ToLookup(k => k.ResultaatTypeId, v => v.BesluitType);

        // For each resultaattype: Set resultaattype-besluittypen [1:N] soft relations matched on besluittype.omschrijving within besluittype.geldigheid
        foreach (var resultaattype in pagedResult)
        {
            List<ResultaatTypeBesluitType> newResultaatTypeBesluitTypen = [];

            foreach (var resultaattypeBesluittype in resultaattype.ResultaatTypeBesluitTypen)
            {
                if (resultaattypeBesluitTypenLookup.Contains(resultaattype.Id))
                {
                    // Set soft relation between resultaattype and besluittype (is matched on omschrijving within geldigheid)
                    var besluitTypenWithinGeldigheid = resultaattypeBesluitTypenLookup[resultaattype.Id]
                        .Where(b => b.Omschrijving == resultaattypeBesluittype.BesluitTypeOmschrijving);

                    newResultaatTypeBesluitTypen.AddRangeUnique(
                        besluitTypenWithinGeldigheid.Select(b => new ResultaatTypeBesluitType { BesluitType = b }),
                        (x, y) => x.BesluitType.Url == y.BesluitType.Url
                    );
                }
            }
            // Re-map only the valid ResultaatTypeBesluitTypen within geldigheid!!
            resultaattype.ResultaatTypeBesluitTypen = newResultaatTypeBesluitTypen;
        }
    }

    private async Task ResolveResultaatTypeInformatieObjectTypeRelations(
        Expression<Func<ResultaatType, bool>> rsinFilter,
        List<ResultaatType> pagedResult,
        DateOnly datumGeldigheid,
        CancellationToken cancellationToken
    )
    {
        var pageIds = pagedResult.Select(r => r.Id).ToList();

        // Build lookup resultaattype-informatieobjecttypen [M:N] soft JOIN between informatieobjecttype.omschrijving within informatieobjecttype.geldigheid
        var resultaattypeInformatieObjectTypenLookup = (
            await _context
                .ResultaatTypen.AsNoTracking()
                .Where(rsinFilter)
                .Where(r => pageIds.Contains(r.Id))
                .Join(
                    _context.ResultaatTypeInformatieObjectTypen,
                    o => o.Id,
                    i => i.ResultaatTypeId,
                    (z, a) => new { ResultaatType = z, a.InformatieObjectTypeOmschrijving }
                )
                .Join(
                    _context.InformatieObjectTypen.Where(b => !b.Concept),
                    k => k.InformatieObjectTypeOmschrijving,
                    i => i.Omschrijving,
                    (z, i) => new { ResultaatType = z, InformatieObjectType = i }
                )
                .Where(i => i.ResultaatType.ResultaatType.ZaakType.CatalogusId == i.InformatieObjectType.CatalogusId)
                .Where(i =>
                    datumGeldigheid >= i.InformatieObjectType.BeginGeldigheid
                    && (i.InformatieObjectType.EindeGeldigheid == null || datumGeldigheid <= i.InformatieObjectType.EindeGeldigheid)
                )
                .Select(k => new { ResultaatTypeId = k.ResultaatType.ResultaatType.Id, k.InformatieObjectType })
                .ToListAsync(cancellationToken)
        ).ToLookup(k => k.ResultaatTypeId, v => v.InformatieObjectType);

        // For each resultaattype: Set resultaattype-informatieobjecttypen [1:N] soft relations matched on informatieobjecttype.omschrijving within informatieobjecttype.geldigheid
        foreach (var resultaattype in pagedResult)
        {
            List<ResultaatTypeInformatieObjectType> newResultaatTypeInformatieObjectTypen = [];

            foreach (var resultaattypeInformatieObjectType in resultaattype.ResultaatTypeInformatieObjectTypen)
            {
                var informatieObjectTypenWithinGeldigheid = resultaattypeInformatieObjectTypenLookup[resultaattype.Id]
                    .Where(i => i.Omschrijving == resultaattypeInformatieObjectType.InformatieObjectTypeOmschrijving)
                    .ToList();

                if (informatieObjectTypenWithinGeldigheid.Count == 0)
                {
                    // Note: No informatieobjecttype (yet) within geldigheid; keep the soft reference (its omschrijving is still part of the response)
                    newResultaatTypeInformatieObjectTypen.AddRangeUnique(
                        [
                            new ResultaatTypeInformatieObjectType
                            {
                                InformatieObjectTypeOmschrijving = resultaattypeInformatieObjectType.InformatieObjectTypeOmschrijving,
                            },
                        ],
                        (x, y) =>
                            x.InformatieObjectTypeOmschrijving == y.InformatieObjectTypeOmschrijving
                            && x.InformatieObjectType == null
                            && y.InformatieObjectType == null
                    );

                    continue;
                }

                // Set soft relation between resultaattype and informatieobjecttype (is matched on omschrijving within geldigheid)
                newResultaatTypeInformatieObjectTypen.AddRangeUnique(
                    informatieObjectTypenWithinGeldigheid.Select(i => new ResultaatTypeInformatieObjectType
                    {
                        InformatieObjectTypeOmschrijving = i.Omschrijving,
                        InformatieObjectType = i,
                    }),
                    (x, y) =>
                        x.InformatieObjectType != null && y.InformatieObjectType != null && x.InformatieObjectType.Url == y.InformatieObjectType.Url
                );
            }

            // Re-map the resolved ResultaatTypeInformatieObjectTypen within geldigheid and keep the soft references (not resolved yet)!!
            resultaattype.ResultaatTypeInformatieObjectTypen = newResultaatTypeInformatieObjectTypen;
        }
    }
}

internal static class IResultaatQueryableExtension
{
    public static IQueryable<ResultaatType> Where(this IQueryable<ResultaatType> resultaten, Models.v1._3.GetAllResultaatTypenFilter filter)
    {
        Guid zaakTypeId = default;
        if (filter.ZaakType != null)
        {
            zaakTypeId = Guid.Parse(filter.ZaakType.Split('/').Last());
        }

        var datumGeldigheid = filter.DatumGeldigheid;

        return resultaten
            .WhereIf(
                filter.Status != ConceptStatus.alles,
                r =>
                    (filter.Status == ConceptStatus.concept && r.ZaakType.Concept)
                    || (filter.Status == ConceptStatus.definitief && !r.ZaakType.Concept)
            )
            .WhereIf(filter.ZaakType != null, r => r.ZaakType.Id == zaakTypeId)
            .WhereIf(filter.ZaaktypeIdentificatie != null, r => r.ZaakType.Identificatie == filter.ZaaktypeIdentificatie)
            // Note: Compared as nullable values (only applied when a datumGeldigheid is given), so nothing is dereferenced that may be null
            .WhereIf(
                datumGeldigheid.HasValue,
                z => datumGeldigheid >= z.BeginGeldigheid && (z.EindeGeldigheid == null || datumGeldigheid <= z.EindeGeldigheid)
            );
    }
}

class GetAllResultaatTypenQuery : IRequest<QueryResult<PagedResult<ResultaatType>>>
{
    public Models.v1._3.GetAllResultaatTypenFilter GetAllResultaatTypenFilter { get; internal set; }
    public PaginationFilter Pagination { get; internal set; }
}
