using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using OneGround.ZGW.DataAccess;

namespace OneGround.ZGW.Catalogi.DataModel;

[Table("resultaattypeinformatieobjecttypen")]
public class ResultaatTypeInformatieObjectType : OwnedEntity
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("resultaattype_id")]
    public Guid ResultaatTypeId { get; set; }

    [ForeignKey(nameof(ResultaatTypeId))]
    public ResultaatType ResultaatType { get; set; }

    [Column("informatieobjecttype_omschrijving")]
    [MaxLength(80)]
    public string InformatieObjectTypeOmschrijving { get; set; }

    // Note: Not mapped field because this is a soft relation between resultaattype and informatieobjecttype
    //   (soft relation is mapped: informatieobjecttype.omschrijving <-> resultaattypeinformatieobjecttype(v1_4).informatieobjecttype_omschrijving within geldigheid)
    [NotMapped]
    public InformatieObjectType InformatieObjectType { get; set; }
}
