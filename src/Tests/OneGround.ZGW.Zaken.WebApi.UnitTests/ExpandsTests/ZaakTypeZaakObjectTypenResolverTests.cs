using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OneGround.ZGW.Catalogi.Contracts.v1._4.Responses;
using OneGround.ZGW.Zaken.Contracts.v1._7.Responses;
using OneGround.ZGW.Zaken.Web.Expands.v1._7;
using Xunit;

namespace OneGround.ZGW.Zaken.WebApi.UnitTests.ExpandsTests;

public class ZaakTypeZaakObjectTypenResolverTests
{
    [Fact]
    public async Task ResolveAsync_ParentZaaktypeAlreadyHasZaakObjectTypenExpanded_ReadsThemFromParent()
    {
        var items = new List<ZaakObjectTypeResponseDto>
        {
            new() { Url = "http://catalogi.local/api/v1/zaakobjecttypen/1" },
            new() { Url = "http://catalogi.local/api/v1/zaakobjecttypen/2" },
        };
        var zaaktype = new ZaakTypeResponseDto { Expand = new Dictionary<string, object> { ["zaakobjecttypen"] = items } };

        var resolver = new ZaakTypeZaakObjectTypenResolver();
        var resolved = new Dictionary<string, object> { ["zaaktype"] = zaaktype };

        var result = await resolver.ResolveAsync(new ZaakResponseDto(), resolved, new HashSet<string> { "zaaktype", "zaaktype.zaakobjecttypen" });

        Assert.Equal(items.Select(r => r.Url), ((List<ZaakObjectTypeResponseDto>)result).Select(r => r.Url));
    }

    [Fact]
    public async Task ResolveAsync_ParentNotResolved_ReturnsNull()
    {
        var resolver = new ZaakTypeZaakObjectTypenResolver();

        var result = await resolver.ResolveAsync(
            new ZaakResponseDto(),
            new Dictionary<string, object>(),
            new HashSet<string> { "zaaktype.zaakobjecttypen" }
        );

        Assert.Null(result);
    }

    [Fact]
    public void Path_And_Parent_AreCorrect()
    {
        var resolver = new ZaakTypeZaakObjectTypenResolver();

        Assert.Equal("zaaktype.zaakobjecttypen", resolver.Path);
        Assert.Equal("zaaktype", resolver.Parent);
    }
}
