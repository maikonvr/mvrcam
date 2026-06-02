using FluentAssertions;
using MVRCam.Data.Repositories;
using MVRCam.Models;
using MVRCam.Tests.TestSupport;
using Xunit;

namespace MVRCam.Tests.Data;

public class CameraRepositoryTests
{
    private static Camera NewCamera(string name = "Cam") => new()
    {
        Name = name, Host = "192.168.1.10", Port = 554,
        RtspUrl = "rtsp://192.168.1.10:554/stream1", IsEnabled = true
    };

    [Fact]
    public async Task Add_Sets_Id_And_Timestamps()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new CameraRepository(factory);

        var saved = await repo.AddAsync(NewCamera());

        saved.Id.Should().BeGreaterThan(0);
        saved.CreatedAt.Should().NotBe(default);
        saved.UpdatedAt.Should().NotBe(default);
    }

    [Fact]
    public async Task GetAll_Returns_Added_Cameras()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new CameraRepository(factory);
        await repo.AddAsync(NewCamera("A"));
        await repo.AddAsync(NewCamera("B"));

        var all = await repo.GetAllAsync();

        all.Select(c => c.Name).Should().BeEquivalentTo(["A", "B"]);
    }

    [Fact]
    public async Task Update_Persists_Changes_And_Bumps_UpdatedAt()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new CameraRepository(factory);
        var saved = await repo.AddAsync(NewCamera("Old"));
        var firstUpdatedAt = saved.UpdatedAt;

        saved.Name = "New";
        await repo.UpdateAsync(saved);
        var reloaded = await repo.GetByIdAsync(saved.Id);

        reloaded!.Name.Should().Be("New");
        reloaded.UpdatedAt.Should().BeOnOrAfter(firstUpdatedAt);
    }

    [Fact]
    public async Task Delete_Removes_Camera()
    {
        using var factory = new SqliteTestContextFactory();
        var repo = new CameraRepository(factory);
        var saved = await repo.AddAsync(NewCamera());

        await repo.DeleteAsync(saved.Id);

        (await repo.GetByIdAsync(saved.Id)).Should().BeNull();
    }
}
