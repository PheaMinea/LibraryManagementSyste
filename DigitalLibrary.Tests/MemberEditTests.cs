using LibraryManagementSystem.Controllers;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DigitalLibrary.Tests;

public sealed class MemberEditTests
{
    [Fact]
    public async Task Edit_InvalidBoundRequiredFields_ReturnsFormWithValidationErrors()
    {
        using var dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().Options);
        var controller = new MembersController(dbContext, null!, NullLogger<MembersController>.Instance);
        controller.ModelState.AddModelError(nameof(MemberFormViewModel.MemberNumber), "The Member number field is required.");
        var model = new MemberFormViewModel
        {
            Id = 12,
            MemberNumber = null!,
            Email = null!
        };

        var result = await controller.Edit(12, model, CancellationToken.None);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("~/Views/Roles/Members/Edit.cshtml", view.ViewName);
        Assert.Same(model, view.Model);
        Assert.True(controller.ModelState.ContainsKey(nameof(MemberFormViewModel.MemberNumber)));
    }
}