using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using LuarcaDynamicPortfolio.Mvc.Data;
using LuarcaDynamicPortfolio.Mvc.Models.Entities;
using LuarcaDynamicPortfolio.Mvc.Services.Interfaces;

namespace LuarcaDynamicPortfolio.Mvc.Services.Implementations
{
    public class ContentService : IContentService
    {
        private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(15);
        private const string CacheKeyCompany = "content_company";
        private const string CacheKeyProductsActive = "content_products_active";
        private const string CacheKeyContact = "content_contact";
        private const string CacheKeyOwner = "content_owner";
        private const string CacheKeyEducation = "content_education";
        private const string CacheKeySkills = "content_skills";

        private readonly PersonalWebsiteDbContext _context;
        private readonly IAuditService _auditService;
        private readonly IMemoryCache _cache;

        public ContentService(PersonalWebsiteDbContext context, IAuditService auditService, IMemoryCache cache)
        {
            _context = context;
            _auditService = auditService;
            _cache = cache;
        }

        // ==================== 1. ABOUT THE BUSINESS / COMPANY ====================

        public async Task<CompanyInfo> GetCompanyInfoAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKeyCompany, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheDuration;
                var company = await _context.CompanyInfo.AsNoTracking().OrderByDescending(c => c.CompanyInfoId).FirstOrDefaultAsync();
                if (company == null)
                {
                    var newCompany = new CompanyInfo
                    {
                        CompanyName = "Luarca Web Solutions",
                        Tagline = "Building High Quality Web Applications",
                        AboutDescription = "We create clean, secure, and easy-to-use web applications using ASP.NET Core MVC, Entity Framework, and SQL Server.",
                        Mission = "To build reliable, practical software that helps users and businesses get work done efficiently.",
                        Vision = "To deliver well-designed web applications that are simple to use and easy to maintain.",
                        LastModifiedDate = DateTime.Now
                    };
                    _context.CompanyInfo.Add(newCompany);
                    await _context.SaveChangesAsync();
                    return newCompany;
                }
                return company;
            }) ?? new CompanyInfo();
        }

        public async Task<bool> UpdateCompanyInfoAsync(CompanyInfo model, int adminUserId, string? ipAddress)
        {
            var companyName = Truncate(model.CompanyName?.Trim(), 150);
            if (string.IsNullOrWhiteSpace(companyName) || companyName.Length < 2)
            {
                return false;
            }

            CompanyInfo? existing = null;
            if (model.CompanyInfoId > 0)
            {
                existing = await _context.CompanyInfo.FindAsync(model.CompanyInfoId);
            }

            // Fallback to latest record if ID was not matched to prevent duplicate insertion
            if (existing == null)
            {
                existing = await _context.CompanyInfo.OrderByDescending(c => c.CompanyInfoId).FirstOrDefaultAsync();
                if (existing == null)
                {
                    existing = new CompanyInfo();
                    _context.CompanyInfo.Add(existing);
                }
            }

            existing.CompanyName = companyName;
            existing.Tagline = Truncate(model.Tagline?.Trim(), 250);
            existing.AboutDescription = Truncate(model.AboutDescription?.Trim(), 4000);
            existing.Mission = Truncate(model.Mission?.Trim(), 2000);
            existing.Vision = Truncate(model.Vision?.Trim(), 2000);
            existing.LastModifiedDate = DateTime.Now;

            await _context.SaveChangesAsync();
            _cache.Remove(CacheKeyCompany);
            await _auditService.LogAsync(adminUserId, "ADMIN_UPDATE_CONTENT", "Updated About Business/Company section", ipAddress);
            return true;
        }

        // ==================== 2. PRODUCTS AND SERVICES ====================

        public async Task<List<ProductService>> GetProductsServicesAsync(bool activeOnly = false)
        {
            if (activeOnly)
            {
                return await _cache.GetOrCreateAsync(CacheKeyProductsActive, async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = CacheDuration;
                    return await _context.ProductServices
                        .AsNoTracking()
                        .Where(p => p.IsActive)
                        .OrderBy(p => p.DisplayOrder)
                        .ThenBy(p => p.Title)
                        .ToListAsync();
                }) ?? new List<ProductService>();
            }

            return await _context.ProductServices
                .AsNoTracking()
                .OrderBy(p => p.DisplayOrder)
                .ThenBy(p => p.Title)
                .ToListAsync();
        }

        public async Task<ProductService?> GetProductServiceByIdAsync(int id)
        {
            return await _context.ProductServices
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProductServiceId == id);
        }

        public async Task<bool> UpsertProductServiceAsync(ProductService model, int adminUserId, string? ipAddress)
        {
            var title = Truncate(model.Title?.Trim(), 150);
            var description = Truncate(model.Description?.Trim(), 500);
            if (string.IsNullOrWhiteSpace(title) || title.Length < 2 ||
                string.IsNullOrWhiteSpace(description) || description.Length < 3)
            {
                return false;
            }

            var rawCategory = model.Category?.Trim();
            var category = rawCategory switch
            {
                "Product" => "Product",
                "Project" => "Project",
                _ => "Service"
            };

            if (model.ProductServiceId > 0)
            {
                var existing = await _context.ProductServices.FindAsync(model.ProductServiceId);
                if (existing == null) return false;

                existing.Title = title;
                existing.Description = description;
                existing.Category = category;
                existing.Tags = Truncate(model.Tags?.Trim(), 300);
                existing.ActionUrl = Truncate(model.ActionUrl?.Trim(), 300);
                existing.DisplayOrder = Math.Clamp(model.DisplayOrder, 0, 9999);
                existing.IsActive = model.IsActive;

                await _auditService.LogAsync(adminUserId, "ADMIN_UPDATE_CONTENT", $"Updated Product/Service: {title}", ipAddress);
            }
            else
            {
                model.Title = title;
                model.Description = description;
                model.Category = category;
                model.Tags = Truncate(model.Tags?.Trim(), 300);
                model.ActionUrl = Truncate(model.ActionUrl?.Trim(), 300);
                model.DisplayOrder = Math.Clamp(model.DisplayOrder, 0, 9999);

                _context.ProductServices.Add(model);
                await _auditService.LogAsync(adminUserId, "ADMIN_UPDATE_CONTENT", $"Added Product/Service: {title}", ipAddress);
            }

            await _context.SaveChangesAsync();
            _cache.Remove(CacheKeyProductsActive);
            return true;
        }

        public async Task<bool> ToggleProductServiceStatusAsync(int id, bool isActive, int adminUserId, string? ipAddress)
        {
            var item = await _context.ProductServices.FindAsync(id);
            if (item == null) return false;

            item.IsActive = isActive;
            await _context.SaveChangesAsync();
            _cache.Remove(CacheKeyProductsActive);

            await _auditService.LogAsync(adminUserId, "ADMIN_UPDATE_CONTENT",
                $"{(isActive ? "Activated" : "Deactivated")} Product/Service #{id} ({item.Title})", ipAddress);
            return true;
        }

        public async Task<bool> DeleteProductServiceAsync(int id, int adminUserId, string? ipAddress)
        {
            var item = await _context.ProductServices.FindAsync(id);
            if (item == null) return false;

            var title = item.Title;
            _context.ProductServices.Remove(item);
            await _context.SaveChangesAsync();
            _cache.Remove(CacheKeyProductsActive);

            await _auditService.LogAsync(adminUserId, "ADMIN_UPDATE_CONTENT", $"Deleted Product/Service #{id} ({title})", ipAddress);
            return true;
        }

        // ==================== 3. CONTACT INFORMATION ====================

        public async Task<ContactInfo> GetContactInfoAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKeyContact, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheDuration;
                var contact = await _context.ContactInfo.AsNoTracking().OrderByDescending(c => c.ContactInfoId).FirstOrDefaultAsync();
                if (contact == null)
                {
                    var newContact = new ContactInfo
                    {
                        Address = "Cavite, Philippines",
                        ContactNumber = "+63 912 345 6789",
                        Email = "karl.luarca@example.com",
                        OfficeHours = "Monday - Friday: 9:00 AM - 6:00 PM",
                        SocialLinks = "GitHub: github.com/luarca | LinkedIn: linkedin.com/in/karl-luarca",
                        LastModifiedDate = DateTime.Now
                    };
                    _context.ContactInfo.Add(newContact);
                    await _context.SaveChangesAsync();
                    return newContact;
                }
                return contact;
            }) ?? new ContactInfo();
        }

        public async Task<bool> UpdateContactInfoAsync(ContactInfo model, int adminUserId, string? ipAddress)
        {
            ContactInfo? existing = null;
            if (model.ContactInfoId > 0)
            {
                existing = await _context.ContactInfo.FindAsync(model.ContactInfoId);
            }

            // Fallback to latest record if ID was not matched to prevent duplicate insertion
            if (existing == null)
            {
                existing = await _context.ContactInfo.OrderByDescending(c => c.ContactInfoId).FirstOrDefaultAsync();
                if (existing == null)
                {
                    existing = new ContactInfo();
                    _context.ContactInfo.Add(existing);
                }
            }

            existing.Address = Truncate(model.Address?.Trim(), 300);
            existing.ContactNumber = Truncate(model.ContactNumber?.Trim(), 50);
            existing.Email = Truncate(model.Email?.Trim(), 150);
            existing.OfficeHours = Truncate(model.OfficeHours?.Trim(), 150);
            existing.SocialLinks = Truncate(model.SocialLinks?.Trim(), 300);
            existing.LastModifiedDate = DateTime.Now;

            await _context.SaveChangesAsync();
            _cache.Remove(CacheKeyContact);
            await _auditService.LogAsync(adminUserId, "ADMIN_UPDATE_CONTENT", "Updated Contact Information section", ipAddress);
            return true;
        }

        // ==================== 4. OWNER'S INFORMATION ====================

        public async Task<OwnerInfo> GetOwnerInfoAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKeyOwner, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheDuration;
                var owner = await _context.OwnerInfo.AsNoTracking().OrderByDescending(o => o.OwnerInfoId).FirstOrDefaultAsync();
                if (owner == null)
                {
                    var newOwner = new OwnerInfo
                    {
                        FullName = "Karl Ivan B. Luarca",
                        TitleRole = "Full-Stack Web Developer",
                        Bio = "A dedicated web developer with experience building applications using C#, ASP.NET Core MVC, and SQL Server.",
                        ProfileImagePath = "/images/avatar.png",
                        LastModifiedDate = DateTime.Now
                    };
                    _context.OwnerInfo.Add(newOwner);
                    await _context.SaveChangesAsync();
                    return newOwner;
                }
                return owner;
            }) ?? new OwnerInfo();
        }

        public async Task<bool> UpdateOwnerInfoAsync(OwnerInfo model, int adminUserId, string? ipAddress)
        {
            var fullName = Truncate(model.FullName?.Trim(), 150);
            if (string.IsNullOrWhiteSpace(fullName) || fullName.Length < 2)
            {
                return false;
            }

            OwnerInfo? existing = null;
            if (model.OwnerInfoId > 0)
            {
                existing = await _context.OwnerInfo.FindAsync(model.OwnerInfoId);
            }

            // Fallback to latest record if ID was not matched to prevent duplicate insertion
            if (existing == null)
            {
                existing = await _context.OwnerInfo.OrderByDescending(o => o.OwnerInfoId).FirstOrDefaultAsync();
                if (existing == null)
                {
                    existing = new OwnerInfo();
                    _context.OwnerInfo.Add(existing);
                }
            }

            existing.FullName = fullName;
            existing.TitleRole = Truncate(model.TitleRole?.Trim(), 150);
            existing.Bio = Truncate(model.Bio?.Trim(), 4000);
            existing.ProfileImagePath = Truncate(model.ProfileImagePath?.Trim(), 300);
            existing.LastModifiedDate = DateTime.Now;

            await _context.SaveChangesAsync();
            _cache.Remove(CacheKeyOwner);
            await _auditService.LogAsync(adminUserId, "ADMIN_UPDATE_CONTENT", "Updated Owner's Information section", ipAddress);
            return true;
        }

        // ==================== PORTFOLIO COMPATIBILITY ====================

        public async Task<List<Education>> GetEducationAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKeyEducation, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheDuration;
                return await _context.Education
                    .AsNoTracking()
                    .Where(e => e.IsActive)
                    .OrderBy(e => e.DisplayOrder)
                    .ToListAsync();
            }) ?? new List<Education>();
        }

        public async Task<List<Skill>> GetSkillsAsync()
        {
            return await _cache.GetOrCreateAsync(CacheKeySkills, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheDuration;
                return await _context.Skills
                    .AsNoTracking()
                    .Where(s => s.IsActive)
                    .OrderBy(s => s.DisplayOrder)
                    .ToListAsync();
            }) ?? new List<Skill>();
        }

        public async Task<List<Hobby>> GetHobbiesAsync()
        {
            return await _context.Hobbies
                .AsNoTracking()
                .Where(h => h.IsActive)
                .OrderBy(h => h.DisplayOrder)
                .ToListAsync();
        }

        public async Task<List<Project>> GetProjectsAsync()
        {
            return await _context.Projects
                .AsNoTracking()
                .Where(p => p.IsActive)
                .OrderBy(p => p.DisplayOrder)
                .ToListAsync();
        }

        private static string? Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }
    }
}
