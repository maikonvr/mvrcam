using FluentAssertions;
using MVRCam.Infrastructure;
using MVRCam.Models;
using Xunit;

namespace MVRCam.Tests.Infrastructure;

public class RtspUrlBuilderTests
{
    [Fact]
    public void Uses_Manual_RtspUrl_When_Present_Without_Credentials()
    {
        var cam = new Camera { RtspUrl = "rtsp://192.168.1.10:554/stream1" };

        RtspUrlBuilder.Build(cam, password: null)
            .Should().Be("rtsp://192.168.1.10:554/stream1");
    }

    [Fact]
    public void Injects_Credentials_Into_Manual_Url_When_Missing()
    {
        var cam = new Camera { RtspUrl = "rtsp://192.168.1.10:554/stream1", Username = "admin" };

        RtspUrlBuilder.Build(cam, password: "p@ss")
            .Should().Be("rtsp://admin:p%40ss@192.168.1.10:554/stream1");
    }

    [Fact]
    public void Keeps_Existing_Credentials_In_Manual_Url()
    {
        var cam = new Camera { RtspUrl = "rtsp://user:pwd@192.168.1.10:554/stream1", Username = "admin" };

        RtspUrlBuilder.Build(cam, password: "ignored")
            .Should().Be("rtsp://user:pwd@192.168.1.10:554/stream1");
    }

    [Fact]
    public void Throws_When_No_Url_And_No_Host()
    {
        var cam = new Camera();
        var act = () => RtspUrlBuilder.Build(cam, null);
        act.Should().Throw<InvalidOperationException>();
    }
}
