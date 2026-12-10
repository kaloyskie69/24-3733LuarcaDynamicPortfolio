using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using LuarcaDynamicPortfolio.Mvc.Data;
using LuarcaDynamicPortfolio.Mvc.Models.Entities;
using LuarcaDynamicPortfolio.Mvc.Models.ViewModels.Account;
using LuarcaDynamicPortfolio.Mvc.Services.Interfaces;

namespace LuarcaDynamicPortfolio.Mvc.Services.Implementations
{
    public class UserService : IUserService
    {
        private readonly PersonalWebsiteDbContext _context;
        private readonly IPasswordHasherService _passwordHasher;
        private readonly IAuditService _auditService;
        private readonly IMemoryCache _cache;

        public UserService(
            PersonalWebsiteDbContext context,
            IPasswordHasherService passwordHasher,
            IAuditService auditService,
            IMemoryCache cache)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _auditService = auditService;
            _cache = cache;
        }

        public async Task<User?> GetByIdAsync(int userId)
        {
            return await _context.Users
                .AsNoTracking()
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.UserId == userId);
        }

        public async Task<User?> GetByUsernameOrEmailAsync(string usernameOrEmail)
        {
            var trimmed = usernameOrEmail.Trim();
            return await _context.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Username == trimmed || u.Email == trimmed);
        }

        public async Task<bool> UsernameOrEmailExistsAsync(string username, string email)
        {
            var u = username.Trim();
            var e = email.Trim();
            return await _context.Users
                .AsNoTracking()
                .AnyAsync(x => x.Username == u || x.Email == e);
        }

        public async Task<(bool Success, string? Error, User? User)> AuthenticateAsync(string usernameOrEmail, string password)
        {
            if (string.IsNullOrWhiteSpace(usernameOrEmail) || string.IsNullOrEmpty(password))
            {
                return (false, "Invalid username or password.", null);
            }

            var user = await GetByUsernameOrEmailAsync(usernameOrEmail);
            if (user == null)
            {
                return (false, "Invalid username or password.", null);
            }

            if (!user.IsActive)
            {
                return (false, "Your account has been deactivated. Please contact an administrator.", null);
            }

            bool isValid = _passwordHasher.VerifyPassword(password, user.PasswordHash, user.PasswordSalt);
            if (!isValid)
            {
                return (false, "Invalid username or password.", null);
            }

            // Update LastLogin timestamp
            user.LastLogin = DateTime.Now;
            await _context.SaveChangesAsync();

            return (true, null, user);
        }

        public async Task<(bool Success, string? Error, User? User)> RegisterAsync(RegisterViewModel model, string? ipAddress)
        {
            var u = model.Username.Trim();
            var e = model.Email.Trim();
            var fullName = model.FullName.Trim();

            if (fullName.Length < 2)
            {
                return (false, "Full Name must be at least 2 characters.", null);
            }

            if (string.IsNullOrWhiteSpace(model.Password))
            {
                return (false, "Password cannot contain only spaces.", null);
            }

            var duplicates = await _context.Users
                .AsNoTracking()
                .Where(x => x.Username == u || x.Email == e)
                .Select(x => new { x.Username, x.Email })
                .ToListAsync();

            if (duplicates.Any(x => string.Equals(x.Username, u, StringComparison.OrdinalIgnoreCase)))
            {
                return (false, "The chosen username is already taken.", null);
            }

            if (duplicates.Any(x => string.Equals(x.Email, e, StringComparison.OrdinalIgnoreCase)))
            {
                return (false, "An account with this email address already exists.", null);
            }

            _passwordHasher.CreatePasswordHash(model.Password, out string hash, out string salt);

            var user = new User
            {
                Username = u,
                Email = e,
                FullName = fullName,
                PasswordHash = hash,
                PasswordSalt = salt,
                RoleId = 2, // Regular User role
                IsActive = true,
                DateCreated = DateTime.Now
            };

            _context.Users.Add(user);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                _context.Entry(user).State = EntityState.Detached;
                return (false, "Username or email address is already registered.", null);
            }

            await _auditService.LogAsync(user.UserId, "SIGNUP", $"User registered as '{user.Username}'", ipAddress);

            return (true, null, user);
        }

        public async Task<(bool Success, string? Error)> UpdateProfileAsync(int userId, string fullName, string email, string? ipAddress)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return (false, "User account was not found.");
            }

            if (!user.IsActive)
            {
                return (false, "Your account has been deactivated.");
            }

            var trimmedName = fullName.Trim();
            if (trimmedName.Length < 2)
            {
                return (false, "Full Name must be at least 2 characters.");
            }

            var trimmedEmail = email.Trim();
            var emailExists = await _context.Users
                .AsNoTracking()
                .AnyAsync(u => u.Email == trimmedEmail && u.UserId != userId);
            if (emailExists)
            {
                return (false, "That email address is already in use by another account.");
            }

            if (string.Equals(user.FullName, trimmedName, StringComparison.Ordinal) &&
                string.Equals(user.Email, trimmedEmail, StringComparison.Ordinal))
            {
                return (true, null);
            }

            user.FullName = trimmedName;
            user.Email = trimmedEmail;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return (false, "That email address is already in use by another account.");
            }

            await _auditService.LogAsync(userId, "UPDATE_PROFILE", "User updated personal profile information", ipAddress);

            return (true, null);
        }

        public async Task<(bool Success, string? Error)> ChangePasswordAsync(int userId, string currentPassword, string newPassword, string? ipAddress)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return (false, "User not found.");

            if (!user.IsActive)
            {
                return (false, "Your account has been deactivated.");
            }

            if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6 || newPassword.Length > 100)
            {
                return (false, "New password must be between 6 and 100 characters long and cannot be only spaces.");
            }

            if (!_passwordHasher.VerifyPassword(currentPassword, user.PasswordHash, user.PasswordSalt))
            {
                return (false, "Current password does not match.");
            }

            if (string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
            {
                return (false, "New password must be different from your current password.");
            }

            _passwordHasher.CreatePasswordHash(newPassword, out string newHash, out string newSalt);
            user.PasswordHash = newHash;
            user.PasswordSalt = newSalt;

            await _context.SaveChangesAsync();
            await _auditService.LogAsync(userId, "CHANGE_PASSWORD", "User successfully changed password", ipAddress);

            return (true, null);
        }

        public async Task<List<User>> GetAllUsersAsync()
        {
            return await _context.Users
                .AsNoTracking()
                .Include(u => u.Role)
                .OrderByDescending(u => u.DateCreated)
                .ToListAsync();
        }

        public async Task<(bool Success, string? Error)> SetUserActiveStatusAsync(int userId, bool isActive, int adminUserId, string? ipAddress)
        {
            // Safety: Admin cannot deactivate their own account
            if (userId == adminUserId && !isActive)
            {
                return (false, "You cannot deactivate your own administrator account.");
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return (false, "User account was not found.");
            }

            if (user.RoleId == 1 && !isActive)
            {
                var otherActiveAdminExists = await _context.Users
                    .AsNoTracking()
                    .AnyAsync(u => u.RoleId == 1 && u.IsActive && u.UserId != userId);
                if (!otherActiveAdminExists)
                {
                    return (false, "Cannot deactivate the last active administrator account.");
                }
            }

            if (user.IsActive == isActive)
            {
                return (true, null);
            }

            user.IsActive = isActive;
            await _context.SaveChangesAsync();
            _cache.Remove($"user_auth_state_{userId}");

            await _auditService.LogAsync(adminUserId, "ADMIN_TOGGLE_STATUS",
                $"Admin set user #{userId} ({user.Username}) to {(isActive ? "Active" : "Inactive")}", ipAddress);

            return (true, null);
        }

        public async Task<(bool Success, string? Error)> DeleteUserAsync(int userId, int adminUserId, string? ipAddress)
        {
            // Safety: Admin cannot delete their own account
            if (userId == adminUserId)
            {
                return (false, "You cannot delete your own administrator account.");
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                return (false, "User account was not found.");
            }

            if (user.RoleId == 1 && user.IsActive)
            {
                var otherActiveAdminExists = await _context.Users
                    .AsNoTracking()
                    .AnyAsync(u => u.RoleId == 1 && u.IsActive && u.UserId != userId);
                if (!otherActiveAdminExists)
                {
                    return (false, "Cannot delete the last active administrator account.");
                }
            }

            // Resolve foreign keys before deletion to prevent SQL reference constraint exceptions
            // 1. Delete associated audit logs (same as sp_Admin_DeleteUser)
            var logs = await _context.AuditLogs.Where(a => a.UserId == userId).ToListAsync();
            _context.AuditLogs.RemoveRange(logs);

            // 2. Nullify any PersonalDetails modified by this user
            var modifiedDetails = await _context.PersonalDetails.Where(p => p.LastModifiedBy == userId).ToListAsync();
            foreach (var pd in modifiedDetails)
            {
                pd.LastModifiedBy = null;
            }

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();
            _cache.Remove($"user_auth_state_{userId}");

            await _auditService.LogAsync(adminUserId, "ADMIN_DELETE_USER",
                $"Admin deleted user #{userId} ({user.Username})", ipAddress);

            return (true, null);
        }

        public async Task<(int Total, int Active, int Inactive, int Admin, int Regular, int Signups7Days)> GetUserStatsAsync()
        {
            var sevenDaysAgo = DateTime.Now.AddDays(-7);
            var stats = await _context.Users
                .AsNoTracking()
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Total = g.Count(),
                    Active = g.Count(u => u.IsActive),
                    Admin = g.Count(u => u.RoleId == 1),
                    Regular = g.Count(u => u.RoleId == 2),
                    Signups7Days = g.Count(u => u.DateCreated >= sevenDaysAgo)
                })
                .FirstOrDefaultAsync();

            if (stats == null)
            {
                return (0, 0, 0, 0, 0, 0);
            }

            return (stats.Total, stats.Active, stats.Total - stats.Active, stats.Admin, stats.Regular, stats.Signups7Days);
        }

        public async Task<List<AuditLog>> GetRecentActivityAsync(int count = 20)
        {
            return await _context.AuditLogs
                .AsNoTracking()
                .Include(a => a.User)
                .OrderByDescending(a => a.ActionDate)
                .Take(count)
                .ToListAsync();
        }
    }
}
