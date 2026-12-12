
using Microsoft.AspNetCore.Identity;

namespace TripMate.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string? FullName { get; set; }
    }
}
