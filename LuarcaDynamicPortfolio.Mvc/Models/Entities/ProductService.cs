using System.ComponentModel.DataAnnotations;

namespace LuarcaDynamicPortfolio.Mvc.Models.Entities
{
    public class ProductService
    {
        public int ProductServiceId { get; set; }

        [Required(ErrorMessage = "Title is required.")]
        [StringLength(150, MinimumLength = 2, ErrorMessage = "Title must be between 2 and 150 characters.")]
        [RegularExpression(@"^.*\S.*$", ErrorMessage = "Title cannot be blank.")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Description is required.")]
        [StringLength(500, MinimumLength = 3, ErrorMessage = "Description must be between 3 and 500 characters.")]
        [RegularExpression(@"^.*\S.*$", ErrorMessage = "Description cannot be blank.")]
        public string Description { get; set; } = string.Empty;

        [Required(ErrorMessage = "Category is required.")]
        [StringLength(50, ErrorMessage = "Category cannot exceed 50 characters.")]
        [RegularExpression(@"^(Service|Product|Project)$", ErrorMessage = "Category must be Service, Product, or Project.")]
        public string Category { get; set; } = "Service"; // Product, Service, or Project

        [StringLength(300, ErrorMessage = "Tags cannot exceed 300 characters.")]
        public string? Tags { get; set; } // e.g., "Web App, C#, Cloud"

        [StringLength(300, ErrorMessage = "Link URL cannot exceed 300 characters.")]
        [RegularExpression(@"^https?://[^\s/$.?#].[^\s]*$", ErrorMessage = "Link URL must be a valid URL starting with http:// or https://.")]
        public string? ActionUrl { get; set; }

        [Range(0, 9999, ErrorMessage = "Display Order must be between 0 and 9999.")]
        public int DisplayOrder { get; set; } = 0;

        public bool IsActive { get; set; } = true;
    }
}
