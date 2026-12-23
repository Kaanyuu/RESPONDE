using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Responde.Controllers;
using Responde.Data;
using Responde.Models;
using Responde.Tests.TestHelpers;

namespace Responde.Tests.Controllers;

public class ReportControllerTests
{
    private static async Task<TrackReportViewModel> Track(AppDbContext db, string? code)
    {
        var controller = new ReportController(db, NullLogger<ReportController>.Instance);
        var view = Assert.IsType<ViewResult>(await controller.Track(code));
        return Assert.IsType<TrackReportViewModel>(view.Model);
    }

    private static async Task<AppDbContext> DbWithReport()
    {
        var db = TestDb.Create();
        db.EmergencyReports.Add(new EmergencyReport
        {
            ReferenceCode = "RSP-K7M2QX",
            EmergencyType = new EmergencyType { Name = "Flood" },
            IncidentLoc = "Test street",
            IncidentDescription = "Rising water",
            Status = ReportStatus.Verified
        });
        await db.SaveChangesAsync();
        return db;
    }

    [Fact]
    public async Task Track_WithoutCode_ShowsEmptyForm()
    {
        using var db = TestDb.Create();

        var model = await Track(db, null);

        Assert.Null(model.Code);
        Assert.Null(model.Error);
        Assert.Null(model.Result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Track_BlankCode_AsksForCode(string code)
    {
        using var db = TestDb.Create();

        var model = await Track(db, code);

        Assert.Equal("Please enter your reference code.", model.Error);
        Assert.Null(model.Result);
    }

    [Theory]
    [InlineData("RSP-K7M2QX")]
    [InlineData("  k7m2qx ")]
    [InlineData("rsp k7m2qx")]
    public async Task Track_ExistingCode_ReturnsReport(string code)
    {
        using var db = await DbWithReport();

        var model = await Track(db, code);

        Assert.Null(model.Error);
        Assert.NotNull(model.Result);
        Assert.Equal("RSP-K7M2QX", model.Result.ReferenceCode);
        Assert.Equal("Flood", model.Result.EmergencyType);
        Assert.Equal(ReportStatus.Verified, model.Result.Status);
    }

    [Fact]
    public async Task Track_UnknownCode_ShowsNotFound()
    {
        using var db = await DbWithReport();

        var model = await Track(db, "RSP-ZZZZZZ");

        Assert.Null(model.Result);
        Assert.StartsWith("No matching report was found.", model.Error);
    }

    [Fact]
    public async Task Track_DatabaseFailure_ShowsGenericError()
    {
        var db = TestDb.Create();
        db.Dispose(); // any query now throws

        var model = await Track(db, "RSP-K7M2QX");

        Assert.Null(model.Result);
        Assert.Equal("Something went wrong. Please try again later.", model.Error);
    }
}