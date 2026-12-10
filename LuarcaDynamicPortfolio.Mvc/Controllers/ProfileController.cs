using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LuarcaDynamicPortfolio.Mvc.Models.ViewModels.Profile;
using LuarcaDynamicPortfolio.Mvc.Services.Interfaces;

namespace LuarcaDynamicPortfolio.Mvc.Controllers
{
    [Authorize] // Requirement: User can modify their own profile
    public class ProfileController : Controller
    {
        private readonly IUserService _userService;

        public ProfileController(IUserService userService)
        {
            _userService = userService;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out var userId))
            {
                return RedirectToAction("Login", "Account");
            }

            var user = await _userService.GetByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            var model = new UserProfileViewModel
            {
                UserId = user.UserId,
                Username = user.Username,
                FullName = user.FullName ?? string.Empty,
                Email = user.Email,
                RoleName = user.Role?.RoleName ?? "User",
                DateCreated = user.DateCreated,
                IsActive = user.IsActive
            };

            ViewBag.PasswordModel = new ChangePasswordViewModel();
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(UserProfileViewModel model)
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out var userId) || userId != model.UserId)
            {
                return Forbid();
            }

            if (!ModelState.IsValid)
            {
                // Rehydrate read-only fields so view does not show blank username, blank role, or 0001-01-01 date
                await RehydrateProfileModelAsync(model, userId);
                ViewBag.PasswordModel = new ChangePasswordViewModel();
                return View("Index", model);
            }

            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            var (success, error) = await _userService.UpdateProfileAsync(userId, model.FullName, model.Email, ipAddress);

            if (!success)
            {
                if (!string.IsNullOrEmpty(error) && error.Contains("deactivated", StringComparison.OrdinalIgnoreCase))
                {
                    await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    TempData["ErrorMessage"] = error;
                    return RedirectToAction("Login", "Account");
                }

                var errorField = !string.IsNullOrEmpty(error) && error.Contains("email", StringComparison.OrdinalIgnoreCase)
                    ? nameof(model.Email)
                    : (!string.IsNullOrEmpty(error) && error.Contains("Name", StringComparison.OrdinalIgnoreCase)
                        ? nameof(model.FullName)
                        : string.Empty);

                ModelState.AddModelError(errorField, error ?? "Could not update profile information.");
                await RehydrateProfileModelAsync(model, userId);
                ViewBag.PasswordModel = new ChangePasswordViewModel();
                return View("Index", model);
            }

            // Refresh authentication cookie claims so navbar and greeting reflect updated name/email immediately
            var updatedUser = await _userService.GetByIdAsync(userId);
            if (updatedUser != null)
            {
                var roleName = updatedUser.Role?.RoleName ?? (updatedUser.RoleId == 1 ? "Admin" : "User");
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, updatedUser.UserId.ToString()),
                    new Claim(ClaimTypes.Name, updatedUser.Username),
                    new Claim(ClaimTypes.Email, updatedUser.Email),
                    new Claim(ClaimTypes.Role, roleName),
                    new Claim("FullName", updatedUser.FullName ?? updatedUser.Username)
                };

                var authResult = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                var isPersistent = authResult.Properties?.IsPersistent ?? false;
                var authProperties = new AuthenticationProperties
                {
                    IsPersistent = isPersistent,
                    ExpiresUtc = isPersistent ? DateTimeOffset.UtcNow.AddDays(7) : DateTimeOffset.UtcNow.AddHours(8)
                };

                var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(identity),
                    authProperties);
            }

            TempData["SuccessMessage"] = "Your profile information has been successfully updated!";
            return RedirectToAction("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel passwordModel)
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out var userId))
            {
                return RedirectToAction("Login", "Account");
            }

            if (!ModelState.IsValid)
            {
                var user = await _userService.GetByIdAsync(userId);
                if (user == null)
                {
                    return RedirectToAction("Login", "Account");
                }

                var profileModel = new UserProfileViewModel
                {
                    UserId = user.UserId,
                    Username = user.Username,
                    FullName = user.FullName ?? string.Empty,
                    Email = user.Email,
                    RoleName = user.Role?.RoleName ?? "User",
                    DateCreated = user.DateCreated,
                    IsActive = user.IsActive
                };
                ViewBag.PasswordModel = passwordModel;
                return View("Index", profileModel);
            }

            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
            var (success, error) = await _userService.ChangePasswordAsync(userId, passwordModel.CurrentPassword, passwordModel.NewPassword, ipAddress);

            if (!success)
            {
                if (!string.IsNullOrEmpty(error) && error.Contains("deactivated", StringComparison.OrdinalIgnoreCase))
                {
                    await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    TempData["ErrorMessage"] = error;
                    return RedirectToAction("Login", "Account");
                }

                var user = await _userService.GetByIdAsync(userId);
                if (user == null)
                {
                    return RedirectToAction("Login", "Account");
                }

                var fieldKey = !string.IsNullOrEmpty(error) && error.Contains("New password", StringComparison.OrdinalIgnoreCase)
                    ? nameof(passwordModel.NewPassword)
                    : nameof(passwordModel.CurrentPassword);
                ModelState.AddModelError(fieldKey, error ?? "Failed to change password.");

                var profileModel = new UserProfileViewModel
                {
                    UserId = user.UserId,
                    Username = user.Username,
                    FullName = user.FullName ?? string.Empty,
                    Email = user.Email,
                    RoleName = user.Role?.RoleName ?? "User",
                    DateCreated = user.DateCreated,
                    IsActive = user.IsActive
                };
                ViewBag.PasswordModel = passwordModel;
                return View("Index", profileModel);
            }

            TempData["SuccessMessage"] = "Your password has been changed successfully!";
            return RedirectToAction("Index");
        }

        private async Task RehydrateProfileModelAsync(UserProfileViewModel model, int userId)
        {
            var user = await _userService.GetByIdAsync(userId);
            if (user != null)
            {
                model.Username = user.Username;
                model.RoleName = user.Role?.RoleName ?? "User";
                model.DateCreated = user.DateCreated;
                model.IsActive = user.IsActive;
            }
        }
    }
}
