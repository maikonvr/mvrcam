using FluentAssertions;
using MVRCam.Data.Repositories;
using MVRCam.Tests.TestSupport;
using Xunit;

namespace MVRCam.Tests.Data;

public class AppSettingsRepositoryTests
{
    [Fact]
    public async Task Set_Then_Get_Returns_Value()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new AppSettingsRepository(factory);

        await repo.SetAsync("layout", "Grid3x3");

        (await repo.GetAsync("layout")).Should().Be("Grid3x3");
    }

    [Fact]
    public async Task Set_Existing_Key_Updates_Value()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new AppSettingsRepository(factory);
        await repo.SetAsync("layout", "Single");

        await repo.SetAsync("layout", "Grid4x4");

        (await repo.GetAsync("layout")).Should().Be("Grid4x4");
    }

    [Fact]
    public async Task Get_Unknown_Key_Returns_Null()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new AppSettingsRepository(factory);

        (await repo.GetAsync("missing")).Should().BeNull();
    }
}
