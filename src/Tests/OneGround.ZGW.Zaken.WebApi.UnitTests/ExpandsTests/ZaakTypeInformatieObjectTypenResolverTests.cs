using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OneGround.ZGW.Catalogi.Contracts.v1._4.Responses;
using OneGround.ZGW.Zaken.Contracts.v1._7.Responses;
using OneGround.ZGW.Zaken.Web.Expands.v1._7;
using Xunit;

namespace OneGround.ZGW.Zaken.WebApi.UnitTests.ExpandsTests;

public class ZaakTypeInformatieObjectTypenResolverTests
{
    [Fact]
    public async Task ResolveAsync_ParentZaaktypeAlreadyHasInformatieObjectTypenExpanded_ReadsThemFromParent()
    {
        var items = new List<InformatieObjectTypeResponseDto>
        {
            new() { Url = "http://catalogi.local/api/v1/informatieobjecttypen/1" },
            new() { Url = "http://catalogi.local/api/v1/informatieobjecttypen/2" },
        };
        var zaaktype = new ZaakTypeResponseDto { Expand = new Dictionary<string, object> { ["informatieobjecttypen"] = items } };

        var resolver = new ZaakTypeInformatieObjectTypenResolver();
        var resolved = new Dictionary<string, object> { ["zaaktype"] = zaaktype };

        var result = await resolver.ResolveAsync(
            new ZaakResponseDto(),
            resolved,
            new HashSet<string> { "zaaktype", "zaaktype.informatieobjecttypen" }
        );

        Assert.Equal(items.Select(r => r.Url), ((List<InformatieObjectTypeResponseDto>)result).Select(r => r.Url));
    }

    [Fact]
    public async Task ResolveAsync_ParentNotResolved_ReturnsNull()
    {
        var resolver = new ZaakTypeInformatieObjectTypenResolver();

        var result = await resolver.ResolveAsync(
            new ZaakResponseDto(),
            new Dictionary<string, object>(),
            new HashSet<string> { "zaaktype.informatieobjecttypen" }
        );

        Assert.Null(result);
    }

    [Fact]
    public void Path_And_Parent_AreCorrect()
    {
        var resolver = new ZaakTypeInformatieObjectTypenResolver();

        Assert.Equal("zaaktype.informatieobjecttypen", resolver.Path);
        Assert.Equal("zaaktype", resolver.Parent);
    }
}
