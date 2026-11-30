using OneGround.ZGW.Common.MimeTypes;
using Xunit;

namespace OneGround.OneGround.ZGW.Common.UnitTests;

public class MimeTypeLoaderTests
{
    [Theory]
    [InlineData("application/gpx+xml")]
    [InlineData("application/gpx")]
    [InlineData("application/vnd.ms-outlook")]
    [InlineData("application/pdf")]
    [InlineData("APPLICATION/GPX+XML")]
    public void Contains_KnownMimeType_ReturnsTrue(string mimeType)
    {
        Assert.True(MimeTypeLoader.Contains(mimeType));
    }

    [Theory]
    [InlineData("application/gpx+xml; charset=utf-8")]
    [InlineData("application/gpx+xml;charset=utf-8")]
    [InlineData("  application/gpx+xml  ;  charset=utf-8")]
    public void Contains_KnownMimeTypeWithParameters_ReturnsTrue(string mimeType)
    {
        Assert.True(MimeTypeLoader.Contains(mimeType));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(";charset=utf-8")]
    [InlineData("application/does-not-exist")]
    [InlineData("application/does-not-exist; charset=utf-8")]
    public void Contains_UnknownOrEmptyMimeType_ReturnsFalse(string mimeType)
    {
        Assert.False(MimeTypeLoader.Contains(mimeType));
    }
}
