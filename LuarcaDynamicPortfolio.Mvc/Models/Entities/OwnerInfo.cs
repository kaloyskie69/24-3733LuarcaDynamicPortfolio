using System;
using System.ComponentModel.DataAnnotations;

namespace LuarcaDynamicPortfolio.Mvc.Models.Entities
{
    public class OwnerInfo
    {
        public int OwnerInfoId { get; set; }

        [Required(ErrorMessage = "Full Name is required.")]
        [StringLength(150, MinimumLength = 2, ErrorMessage = "Full Name must be between 2 and 150 characters.")]
        [RegularExpression(@"^.*\S.*$", ErrorMessage = "Full Name cannot be blank.")]
        public string FullName { get; set; } = string.Empty;

        [StringLength(150, ErrorMessage = "Title or Role cannot exceed 150 characters.")]
        public string? TitleRole { get; set; }

        [StringLength(4000, ErrorMessage = "Biography cannot exceed 4000 characters.")]
        public string? Bio { get; set; }

        [StringLength(300, ErrorMessage = "Profile Image Path cannot exceed 300 characters.")]
        [RegularExpression(@"^(/[^\s/][^\s]*|https?://[^\s]+)$", ErrorMessage = "Profile Image Path must be a local path starting with '/' or a valid URL starting with http:// or https://.")]
        public string? ProfileImagePath { get; set; }

        public DateTime LastModifiedDate { get; set; } = DateTime.Now;
    }
}
