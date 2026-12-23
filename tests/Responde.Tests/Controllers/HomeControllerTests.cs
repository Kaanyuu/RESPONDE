using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Responde.Controllers;
using Responde.Data;
using Responde.Models;
using Responde.Tests.TestHelpers;

namespace Responde.Tests.Controllers;

public class HomeControllerTests
{
    private static HomeController Controller(AppDbContext db) =>
        new(db, NullLogger<HomeController>.Instance);
    private static AppDbContext Db(string? name = null, params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(name ?? Guid.NewGuid().ToString());

        using (var seed = new AppDbContext(options.Options))
        {
            seed.EmergencyTypes.AddRange(
                new EmergencyType { EmergencyTypeId = 1, Name = "Flood" },
                new EmergencyType { EmergencyTypeId = 2, Name = "Old", IsActive = false });
            seed.SaveChanges();
        }

        return new AppDbContext(options.AddInterceptors(interceptors).Options);
    }

    private static ReportFormViewModel Form(int typeId = 1) => new()
    {
        EmergencyTypeId = typeId,
        IncidentLoc = "  Test street  ",
        IncidentDescription = " Rising water ",
        ReporterName = "   ",
        ContactNumber = " 09171234567 "
    };

    [Fact]
    public async Task Index_Get_ListsOnlyActiveTypes()
    {
        using var db = Db();

        var view = Assert.IsType<ViewResult>(await Controller(db).Index());
        var model = Assert.IsType<ReportFormViewModel>(view.Model);

        Assert.Equal("Flood", Assert.Single(model.EmergencyTypes).Text);
    }

    [Fact]
    public async Task Index_Post_ValidForm_SavesTrimmedReportAndRedirects()
    {
        using var db = Db();

        var result = Assert.IsType<RedirectToActionResult>(await Controller(db).Index(Form()));
        var report = await db.EmergencyReports.SingleAsync();

        Assert.Equal("Confirmation", result.ActionName);
        Assert.Equal(report.ReferenceCode, result.RouteValues!["code"]);
        Assert.Equal("Test street", report.IncidentLoc);
        Assert.Equal("Rising water", report.IncidentDescription);
        Assert.Equal("09171234567", report.ContactNumber);
        Assert.Null(report.ReporterName);
        Assert.Equal(ReportStatus.Submitted, report.Status);
    }

    [Theory]
    [InlineData(2)]   // retired type
    [InlineData(99)]  // does not exist
    public async Task Index_Post_InvalidType_DoesNotSave(int typeId)
    {
        using var db = Db();
        var controller = Controller(db);

        Assert.IsType<ViewResult>(await controller.Index(Form(typeId)));

        Assert.True(controller.ModelState.ContainsKey("EmergencyTypeId"));
        Assert.Empty(db.EmergencyReports);
    }

    [Fact]
    public async Task Index_Post_InvalidModelState_ReturnsFormWithoutSaving()
    {
        using var db = Db();
        var controller = Controller(db);
        controller.ModelState.AddModelError("IncidentLoc", "Required");
        var form = Form();

        var view = Assert.IsType<ViewResult>(await controller.Index(form));

        Assert.Same(form, view.Model);
        Assert.NotEmpty(form.EmergencyTypes);
        Assert.Empty(db.EmergencyReports);
    }

    [Fact]
    public async Task Index_Post_SameReportTwice_ReusesCode()
    {
        using var db = Db();

        var first = Assert.IsType<RedirectToActionResult>(await Controller(db).Index(Form()));
        var second = Assert.IsType<RedirectToActionResult>(await Controller(db).Index(Form()));

        Assert.Equal(first.RouteValues!["code"], second.RouteValues!["code"]);
        Assert.Equal(1, await db.EmergencyReports.CountAsync());
    }

    [Fact]
    public async Task Index_Post_DuplicateCode_RetriesAndSaves()
    {
        var failures = new FailingSave(times: 2, UniqueViolation());
        using var db = Db(null, failures);

        Assert.IsType<RedirectToActionResult>(await Controller(db).Index(Form()));

        Assert.Equal(3, failures.Attempts);
        Assert.Equal(1, await db.EmergencyReports.CountAsync());
    }

    [Theory]
    [InlineData(true, 5)]   // duplicate code every time: gives up after 5
    [InlineData(false, 1)]  // any other error: no retry
    public async Task Index_Post_SaveFails_KeepsFormAndShowsError(bool duplicate, int attempts)
    {
        var failures = new FailingSave(int.MaxValue,
            duplicate ? UniqueViolation() : new DbUpdateException("down"));
        using var db = Db(null, failures);
        var controller = Controller(db);
        var form = Form();

        var view = Assert.IsType<ViewResult>(await controller.Index(form));

        Assert.Same(form, view.Model);
        Assert.Equal(attempts, failures.Attempts);
        Assert.Equal("Failed to submit report. Please try again.",
            controller.ModelState[string.Empty]!.Errors.Single().ErrorMessage);
    }

    [Fact]
    public async Task Confirmation_ExistingCode_ShowsView()
    {
        using var db = Db();
        var redirect = Assert.IsType<RedirectToActionResult>(await Controller(db).Index(Form()));
        var code = (string)redirect.RouteValues!["code"]!;

        var view = Assert.IsType<ViewResult>(await Controller(db).Confirmation(code));

        Assert.Equal("Confirmation", view.ViewName);
        Assert.Equal(code, view.Model);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("RSP-ZZZZZZ")]
    public async Task Confirmation_MissingOrUnknownCode_RedirectsToIndex(string? code)
    {
        using var db = Db();

        var result = Assert.IsType<RedirectToActionResult>(await Controller(db).Confirmation(code));

        Assert.Equal("Index", result.ActionName);
    }

    [Fact]
    public void Error_IncludesRequestId()
    {
        using var db = Db();
        var controller = Controller(db);
        controller.ControllerContext.HttpContext = new DefaultHttpContext { TraceIdentifier = "trace-1" };

        var view = Assert.IsType<ViewResult>(controller.Error());

        Assert.False(string.IsNullOrEmpty(Assert.IsType<ErrorViewModel>(view.Model).RequestId));
    }

    private static DbUpdateException UniqueViolation() =>
        new("duplicate", new PostgresException("duplicate", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation));

    private sealed class FailingSave(int times, Exception error) : SaveChangesInterceptor
    {
        public int Attempts { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (++Attempts <= times) throw error;
            return new(result);
        }
    }
}