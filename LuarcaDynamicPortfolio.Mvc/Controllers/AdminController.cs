using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using LuarcaDynamicPortfolio.Mvc.Models.Entities;
using LuarcaDynamicPortfolio.Mvc.Models.ViewModels.Admin;
using LuarcaDynamicPortfolio.Mvc.Services.Interfaces;

namespace LuarcaDynamicPortfolio.Mvc.Controllers
{
    [Authorize(Roles = "Admin")] // Requirement: Admin only
    public class AdminController : Controller
    {
        private readonly IUserService _userService;
        private readonly IContentService _contentService;

        public AdminController(IUserService userService, IContentService contentService)
        {
            _userService = userService;
            _contentService = contentService;
        }

        private int GetCurrentAdminId()
        {
            var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(idStr, out var id) ? id : 0;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string activeTab = "users")
        {
            ViewBag.ActiveTab = activeTab;

            var (total, active, inactive, adminCount, regularCount, signups7Days) = await _userService.GetUserStatsAsync();
            var users = await _userService.GetAllUsersAsync();
            var activity = await _userService.GetRecentActivityAsync(25);

            var company = await _contentService.GetCompanyInfoAsync();
            var productsServices = await _contentService.GetProductsServicesAsync(activeOnly: false);
            var contact = await _contentService.GetContactInfoAsync();
            var owner = await _contentService.GetOwnerInfoAsync();

            var viewModel = new AdminDashboardViewModel
            {
                TotalUsers = total,
                ActiveUsers = active,
                InactiveUsers = inactive,
                AdminCount = adminCount,
                RegularUserCount = regularCount,
                SignupsLast7Days = signups7Days,
                Users = users,
                RecentActivity = activity,
                Company = company,
                ProductsServices = productsServices,
                Contact = contact,
                Owner = owner
            };

            return View(viewModel);
        }

        // ==================== USERS MANAGEMENT (View-Only Info & Status Toggle/Delete) ====================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserStatus(int userId, bool isActive)
        {
            var adminId = GetCurrentAdminId();
            if (adminId <= 0) return Challenge();

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var (success, error) = await _userService.SetUserActiveStatusAsync(userId, isActive, adminId, ip);
            if (success)
            {
                TempData["SuccessMessage"] = $"User status has been updated to {(isActive ? "Active" : "Inactive")}.";
            }
            else
            {
                TempData["ErrorMessage"] = error ?? "Could not update user status.";
            }

            return RedirectToAction("Index", new { activeTab = "users" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUser(int userId)
        {
            var adminId = GetCurrentAdminId();
            if (adminId <= 0) return Challenge();

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var (success, error) = await _userService.DeleteUserAsync(userId, adminId, ip);
            if (success)
            {
                TempData["SuccessMessage"] = "User account has been successfully deleted.";
            }
            else
            {
                TempData["ErrorMessage"] = error ?? "Could not delete user account.";
            }

            return RedirectToAction("Index", new { activeTab = "users" });
        }

        // ==================== WEBSITE CONTENT MANAGEMENT (4 Rubric Sections) ====================

        private string GetModelValidationError(string fallback)
        {
            var errors = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct();
            var joined = string.Join(" ", errors);
            return string.IsNullOrWhiteSpace(joined) ? fallback : joined;
        }

        // Section A: About the Business / Company
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCompany(CompanyInfo model)
        {
            var adminId = GetCurrentAdminId();
            if (adminId <= 0) return Challenge();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = GetModelValidationError("Please correct the errors in the Company form.");
                return RedirectToAction("Index", new { activeTab = "content-company" });
            }

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var saved = await _contentService.UpdateCompanyInfoAsync(model, adminId, ip);
            TempData[saved ? "SuccessMessage" : "ErrorMessage"] = saved
                ? "Company information updated successfully!"
                : "Could not save company information.";

            return RedirectToAction("Index", new { activeTab = "content-company" });
        }

        // Section B: Products and Services
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpsertProductService(ProductService model)
        {
            var adminId = GetCurrentAdminId();
            if (adminId <= 0) return Challenge();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = GetModelValidationError("Please correct the errors in the Product/Service form.");
                return RedirectToAction("Index", new { activeTab = "content-products" });
            }

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var saved = await _contentService.UpsertProductServiceAsync(model, adminId, ip);
            TempData[saved ? "SuccessMessage" : "ErrorMessage"] = saved
                ? "Product/Service saved successfully!"
                : "Product/Service item could not be saved or was not found.";

            return RedirectToAction("Index", new { activeTab = "content-products" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleProductServiceStatus(int id, bool isActive)
        {
            var adminId = GetCurrentAdminId();
            if (adminId <= 0) return Challenge();

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var updated = await _contentService.ToggleProductServiceStatusAsync(id, isActive, adminId, ip);
            if (updated)
            {
                TempData["SuccessMessage"] = $"Item status changed to {(isActive ? "Active" : "Inactive")}.";
            }
            else
            {
                TempData["ErrorMessage"] = "Product/Service item was not found.";
            }

            return RedirectToAction("Index", new { activeTab = "content-products" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteProductService(int id)
        {
            var adminId = GetCurrentAdminId();
            if (adminId <= 0) return Challenge();

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var deleted = await _contentService.DeleteProductServiceAsync(id, adminId, ip);
            if (deleted)
            {
                TempData["SuccessMessage"] = "Product/Service permanently deleted!";
            }
            else
            {
                TempData["ErrorMessage"] = "Product/Service item was not found.";
            }

            return RedirectToAction("Index", new { activeTab = "content-products" });
        }

        // Section C: Contact Information
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateContact(ContactInfo model)
        {
            var adminId = GetCurrentAdminId();
            if (adminId <= 0) return Challenge();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = GetModelValidationError("Please correct the errors in the Contact form.");
                return RedirectToAction("Index", new { activeTab = "content-contact" });
            }

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            await _contentService.UpdateContactInfoAsync(model, adminId, ip);
            TempData["SuccessMessage"] = "Contact Information updated successfully!";

            return RedirectToAction("Index", new { activeTab = "content-contact" });
        }

        // Section D: Owner's Information
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOwner(OwnerInfo model)
        {
            var adminId = GetCurrentAdminId();
            if (adminId <= 0) return Challenge();

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = GetModelValidationError("Please correct the errors in the Owner form.");
                return RedirectToAction("Index", new { activeTab = "content-owner" });
            }

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var saved = await _contentService.UpdateOwnerInfoAsync(model, adminId, ip);
            TempData[saved ? "SuccessMessage" : "ErrorMessage"] = saved
                ? "Owner's Information updated successfully!"
                : "Could not save owner information.";

            return RedirectToAction("Index", new { activeTab = "content-owner" });
        }
    }
}
