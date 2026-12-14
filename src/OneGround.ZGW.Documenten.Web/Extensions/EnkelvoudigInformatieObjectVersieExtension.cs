using System;
using System.IO;
using System.Linq;
using OneGround.ZGW.Documenten.DataModel;

namespace OneGround.ZGW.Documenten.Web.Extensions;

public static class EnkelvoudigInformatieObjectVersieExtension
{
    /// <summary>
    /// The informatieobjecttype a version effectively has: its own, and for a version that is not backfilled yet the one of its document. This is the ONE place
    /// of that fallback: use it everywhere (authorization, business rules, response mapping) instead of writing the fallback out.
    /// Precondition: for a version without a type of its own the document (InformatieObject or LatestInformatieObject) must be loaded, otherwise the result is null.
    /// </summary>
    // TODO: Remove the fallback to InformatieObject.LatestInformatieObjectType when the database is fully migrated (versie.InformatieObjectType is always filled)
    public static string EffectiveInformatieObjectType(this EnkelvoudigInformatieObjectVersie versie) =>
        versie.InformatieObjectType ?? (versie.InformatieObject ?? versie.LatestInformatieObject)?.LatestInformatieObjectType;

    /// <summary>
    /// The effective informatieobjecttype (see <see cref="EffectiveInformatieObjectType"/>) without trailing slash: used by the handlers and the business
    /// rules to decide whether an update changes the type.
    /// </summary>
    public static string GetCurrentInformatieObjectType(this EnkelvoudigInformatieObjectVersie versie) =>
        versie.EffectiveInformatieObjectType()?.TrimEnd('/');

    public static void SetLinkToNullWhenInvalid(this EnkelvoudigInformatieObjectVersie versie)
    {
        if (!string.IsNullOrEmpty(versie.Link) && !Uri.IsWellFormedUriString(versie.Link, UriKind.Absolute))
        {
            versie.Link = null;
        }
    }

    public static void EscapeBestandsNaamWhenInvalid(this EnkelvoudigInformatieObjectVersie versie)
    {
        if (versie.Bestandsnaam != null)
        {
            // Note: Under Linux these characters are correct when used in a filename but fails when we added these names in Ceph metadata
            char[] additionalInvalidChars = ['\r', '\n', '\t', '\b'];

            var escapedBestandsnaam = versie.Bestandsnaam;
            foreach (var invalidChar in Path.GetInvalidFileNameChars().Concat(additionalInvalidChars))
            {
                escapedBestandsnaam = escapedBestandsnaam.Replace(invalidChar, '_');
            }
            versie.Bestandsnaam = escapedBestandsnaam;
        }
    }
}
