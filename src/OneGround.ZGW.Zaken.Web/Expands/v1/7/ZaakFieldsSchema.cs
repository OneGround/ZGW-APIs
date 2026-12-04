using OneGround.ZGW.Catalogi.Contracts.v1._4.Responses;
using OneGround.ZGW.Common.Web.Expands.Fields;
using OneGround.ZGW.Documenten.Contracts.v1._7.Responses;
using OneGround.ZGW.Zaken.Contracts.v1;
using OneGround.ZGW.Zaken.Contracts.v1._7.Responses;
using OneGround.ZGW.Zaken.Contracts.v1._7.Responses.ZaakObject;
using OneGround.ZGW.Zaken.Contracts.v1._7.Responses.ZaakRol;

namespace OneGround.ZGW.Zaken.Web.Expands.v1._7;

/// <summary>
/// Builds the schema that the <c>fields</c> selection of POST /zaken/_zoek is validated against. The nested entities follow the DTO graph
/// that the expand mechanism supports.
/// </summary>
public static class ZaakFieldsSchema
{
    public static FieldsSchema Build() =>
        new FieldsSchemaBuilder()
            .Entity<ZaakResponseDto, ZaakTypeResponseDto>("zaaktype")
            .Entity<ZaakTypeResponseDto, CatalogusResponseDto>("catalogus")
            .Entity<ZaakTypeResponseDto, ResultaatTypeResponseDto>("resultaattypen")
            .Entity<ZaakTypeResponseDto, StatusTypeResponseDto>("statustypen")
            .Entity<ZaakTypeResponseDto, BesluitTypeResponseDto>("besluittypen")
            .Entity<ZaakTypeResponseDto, InformatieObjectTypeResponseDto>("informatieobjecttypen")
            .Entity<ZaakTypeResponseDto, ZaakObjectTypeResponseDto>("zaakobjecttypen")
            .Entity<ZaakTypeResponseDto, EigenschapResponseDto>("eigenschappen")
            .Entity<ZaakTypeResponseDto, RolTypeResponseDto>("roltypen")
            // Note: the content of these external documents is unknown to us (see ExternalJsonResolver), so they can only be requested as a whole
            .OpaqueEntity<ZaakTypeResponseDto>("selectielijstProcestype")
            .Entity<ZaakResponseDto, StatusResponseDto>("status")
            .Entity<StatusResponseDto, StatusTypeResponseDto>("statustype")
            .Entity<ZaakResponseDto, ResultaatResponseDto>("resultaat")
            .Entity<ResultaatResponseDto, ResultaatTypeResponseDto>("resultaattype")
            .OpaqueEntity<ResultaatTypeResponseDto>("resultaattypeomschrijving")
            .OpaqueEntity<ResultaatTypeResponseDto>("selectielijstklasse")
            .Entity<ZaakResponseDto, RolResponseDto>("rollen")
            .Entity<RolResponseDto, RolTypeResponseDto>("roltype")
            // Note: "betrokkeneIdentificatie" is an inline, polymorphic nested object -- its shape
            // depends on the ROL's betrokkeneType (see DomainToResponseRegister's
            // CreateRolResponseDto), so plain reflection off RolResponseDto (which doesn't declare
            // it at all) can never find it. Register every possible variant explicitly, one call per
            // type, exactly as FieldsSchemaBuilder.NestedObject's own doc comment prescribes for this
            // case; the validator then checks a requested sub-field against the union of all of them.
            .NestedObject<RolResponseDto, NatuurlijkPersoonZaakRolDto>("betrokkeneIdentificatie")
            .NestedObject<RolResponseDto, NietNatuurlijkPersoonZaakRolDto>("betrokkeneIdentificatie")
            // Note: fully-qualified -- VestigingRolResponseDto.BetrokkeneIdentificatie is typed as
            // v1._5's VestigingZaakRolDto (it carries kvknummer; the v1/base one doesn't), and this
            // file's "using ...Contracts.v1;" would otherwise resolve the unqualified name to the
            // wrong (v1) type, silently rejecting a real field ("kvknummer") as unknown.
            .NestedObject<RolResponseDto, Zaken.Contracts.v1._5.VestigingZaakRolDto>("betrokkeneIdentificatie")
            .NestedObject<RolResponseDto, OrganisatorischeEenheidZaakRolDto>("betrokkeneIdentificatie")
            .NestedObject<RolResponseDto, MedewerkerZaakRolDto>("betrokkeneIdentificatie")
            .Entity<ZaakResponseDto, ZaakObjectResponseDto>("zaakobjecten")
            .Entity<ZaakObjectResponseDto, ZaakObjectTypeResponseDto>("zaakobjecttype")
            // Note: "objectIdentificatie" is an inline, polymorphic nested object -- its shape depends
            // on the ZAAKOBJECT's objectType (see DomainToResponseRegister's
            // CreateZaakObjectResponseDto), so plain reflection off ZaakObjectResponseDto (which
            // doesn't declare it at all) can never find it. Register every possible variant explicitly,
            // same reasoning as "betrokkeneIdentificatie" on RolResponseDto above. None of these eight
            // payload types has a v1._5-local override (unlike VestigingZaakRolDto), so no
            // fully-qualification is needed here.
            .NestedObject<ZaakObjectResponseDto, AdresZaakObjectDto>("objectIdentificatie")
            .NestedObject<ZaakObjectResponseDto, BuurtZaakObjectDto>("objectIdentificatie")
            .NestedObject<ZaakObjectResponseDto, PandZaakObjectDto>("objectIdentificatie")
            .NestedObject<ZaakObjectResponseDto, KadastraleOnroerendeZaakObjectDto>("objectIdentificatie")
            .NestedObject<ZaakObjectResponseDto, GemeenteZaakObjectDto>("objectIdentificatie")
            .NestedObject<ZaakObjectResponseDto, TerreinGebouwdObjectZaakObjectDto>("objectIdentificatie")
            .NestedObject<ZaakObjectResponseDto, OverigeZaakObjectDto>("objectIdentificatie")
            .NestedObject<ZaakObjectResponseDto, WozWaardeZaakObjectDto>("objectIdentificatie")
            .Entity<ZaakResponseDto, ZaakContactmomentResponseDto>("zaakcontactmomenten")
            // Note: no v1._7 version of ZAAKVERZOEK exists, the v1._5 dto is what ZaakZaakVerzoekenResolver returns
            .Entity<ZaakResponseDto, Zaken.Contracts.v1._5.Responses.ZaakVerzoekResponseDto>("zaakverzoeken")
            .Entity<ZaakResponseDto, ZaakEigenschapResponseDto>("eigenschappen")
            .Entity<ZaakEigenschapResponseDto, EigenschapResponseDto>("eigenschap")
            .Entity<ZaakResponseDto, ZaakInformatieObjectResponseDto>("zaakinformatieobjecten")
            // Note: registered against the base EnkelvoudigInformatieObjectResponseDto, not the
            // IExpandable EnkelvoudigInformatieObjectGetResponseDto that ZaakInformatieObjectInformatieObjectResolver
            // actually returns at runtime -- the schema only needs the scalar/entity graph for
            // validation, and GetResponseDto's scalars are identical (it only adds "_expand", already
            // excluded by FieldsSchema).
            .Entity<ZaakInformatieObjectResponseDto, EnkelvoudigInformatieObjectResponseDto>("informatieobject")
            // Note: no "informatieobjecttype.catalogus" registration here -- that would be a 4th
            // nesting level from ZAAK, which exceeds the VNG ZGW spec's 3-level expand cap (see
            // SupportedExpands's own remark).
            .Entity<EnkelvoudigInformatieObjectResponseDto, InformatieObjectTypeResponseDto>("informatieobjecttype")
            // Note: self-referential -- HOOFDZAAK/DEELZAKEN are themselves ZAAK. ZaakHoofdzaakResolver/
            // ZaakDeelzakenResolver reuse the same ExpandEngine<ZaakResponseDto> for "hoofdzaak.*"/
            // "deelzaken.*", so these two schema entries are what let the FieldsValidator follow that
            // same recursive graph. "hoofdzaak.deelzaken" (nesting deelzaken under hoofdzaak) IS
            // supported too, but only as far as "...deelzaken.zaaktype"/"...status"/"...resultaat" --
            // see ZaakSelfReferenceExpandPaths.BuildDeelzakenUnder's own remarks for why it stops there
            // (a 4th nesting level would exceed the VNG ZGW spec's 3-level expand cap). The schema graph
            // itself doesn't need a separate entry for that -- "hoofdzaak"/"deelzaken" being registered
            // against the same ZaakResponseDto type already lets FieldsValidator recurse through either
            // in any combination; AdditionalPaths (not this schema) is what actually gates which
            // combinations are allowed.
            .Entity<ZaakResponseDto, ZaakResponseDto>("hoofdzaak")
            .Entity<ZaakResponseDto, ZaakResponseDto>("deelzaken")
            // Note: also self-referential, like hoofdzaak/deelzaken above. The narrower nested scope
            // (no catalogus/rollen/zaakobjecten/zaakinformatieobjecten under "relevanteanderezaken") is
            // enforced by ZaakRelevanteAndereZakenResolver's own (deliberately smaller) AdditionalPaths,
            // not by this schema entry -- the entity-type registration itself is necessarily the same
            // ZaakResponseDto graph shared by every "Zaak-shaped" expand root.
            .Entity<ZaakResponseDto, ZaakResponseDto>("relevanteanderezaken")
            // Note: the content of these two comes from an external API and is unknown to us (see ExternalJsonResolver), so a field
            // selection on them is impossible. They can only be requested as a whole: { "communicatiekanaal": [] }.
            .OpaqueEntity<ZaakResponseDto>("communicatiekanaal")
            .OpaqueEntity<ZaakResponseDto>("selectielijstklasse")
            .Build();
}
