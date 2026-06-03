using FluentAssertions;
using MVRCam.Infrastructure;
using Xunit;

namespace MVRCam.Tests.Infrastructure;

public class VlcZoomTests
{
    [Theory]
    [InlineData(0.5, 1.0)]
    [InlineData(1.0, 1.0)]
    [InlineData(2.0, 2.0)]
    [InlineData(4.0, 4.0)]
    [InlineData(5.0, 4.0)]
    public void Clamp_Keeps_Factor_Within_Bounds(double input, double expected)
    {
        VlcZoom.Clamp(input).Should().Be(expected);
    }

    [Fact]
    public void StepIn_Increases_By_Step_Until_Max()
    {
        VlcZoom.StepIn(1.0).Should().Be(1.25);
        VlcZoom.StepIn(3.8).Should().Be(4.0); // soma 4.05 e limitada ao maximo
    }

    [Fact]
    public void StepOut_Decreases_By_Step_Until_Min()
    {
        VlcZoom.StepOut(2.0).Should().Be(1.75);
        VlcZoom.StepOut(1.0).Should().Be(1.0); // nao passa do minimo
    }

    [Fact]
    public void Clamp_Handles_NaN_And_Infinity()
    {
        VlcZoom.Clamp(double.NaN).Should().Be(VlcZoom.MinZoom);
        VlcZoom.Clamp(double.PositiveInfinity).Should().Be(VlcZoom.MaxZoom);
        VlcZoom.Clamp(double.NegativeInfinity).Should().Be(VlcZoom.MinZoom);
    }

    [Fact]
    public void CropGeometry_Returns_Empty_When_No_Zoom()
    {
        VlcZoom.CropGeometry(1920, 1080, 1.0).Should().BeEmpty();
    }

    [Fact]
    public void CropGeometry_Returns_Empty_When_Dimensions_Invalid()
    {
        VlcZoom.CropGeometry(0, 0, 2.0).Should().BeEmpty();
    }

    [Fact]
    public void CropGeometry_Crops_Centered_Region_For_Factor()
    {
        VlcZoom.CropGeometry(1920, 1080, 2.0).Should().Be("960x540+480+270");
    }
}
