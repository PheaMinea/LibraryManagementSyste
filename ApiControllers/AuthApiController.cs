using LibraryManagementSystem.DTOs;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.ApiControllers;

[ApiController]
[Route("api/auth")]
public class AuthApiController : ControllerBase
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public AuthApiController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthenticatedUserDto>>> Login(LoginRequestDto input)
    {
        var user = await _userManager.FindByEmailAsync(input.Email.Trim());
        var result = user is null
            ? Microsoft.AspNetCore.Identity.SignInResult.Failed
            : await _signInManager.PasswordSignInAsync(user, input.Password, input.RememberMe, lockoutOnFailure: true);
        if (!result.Succeeded || user is null)
        {
            return Unauthorized(new ApiResponse<object>(false, null, "Invalid email or password."));
        }

        var roles = await _userManager.GetRolesAsync(user);
        return Ok(new ApiResponse<AuthenticatedUserDto>(true,
            new AuthenticatedUserDto(user.Id, user.Email ?? string.Empty, user.DisplayName, roles.ToArray())));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<ApiResponse<AuthenticatedUserDto>>> Me()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return Unauthorized(new ApiResponse<object>(false, null, "The signed-in account is no longer available."));
        }

        var roles = await _userManager.GetRolesAsync(user);
        return Ok(new ApiResponse<AuthenticatedUserDto>(true,
            new AuthenticatedUserDto(user.Id, user.Email ?? string.Empty, user.DisplayName, roles.ToArray())));
    }
}