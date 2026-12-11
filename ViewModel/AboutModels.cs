using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.ViewModel
{
    // Project and author details for the About page.
    // Filled from the "About" section of appsettings.json, so the names
    // can be changed without touching the page.
    public class AboutSettings
    {
        public string Version { get; set; } = "1.0";
        public string Course { get; set; } = "";
        public string Section { get; set; } = "";
        public string Instructor { get; set; } = "";
        public string School { get; set; } = "";
        public string SchoolYear { get; set; } = "";
        public string ContactEmail { get; set; } = "";
        public string ContactPhone { get; set; } = "";
        public List<AboutAuthor> Authors { get; set; } = new();

        // True once at least one author name has been filled in.
        public bool HasAuthors => Authors.Any(a => !string.IsNullOrWhiteSpace(a.Name));
    }

    public class AboutAuthor
    {
        public string Name { get; set; } = "";
        public string Contribution { get; set; } = "";
    }

    // The "Contact us" form. Validation messages show under each field.
    public class ContactForm
    {
        // Who reads each topic, following the role rules (docs/shyft-roles.md):
        // account and system problems go to the System Administrator,
        // leave and credit questions go to HR.
        public static readonly (string Value, string Label, string SentTo)[] Topics =
        {
            ("account", "Log in or account problem", "System Administrator"),
            ("leave", "Leave credits or a request", "HR"),
            ("bug", "Report a problem with Shyft", "System Administrator"),
            ("other", "Something else", "System Administrator"),
        };

        [Required(ErrorMessage = "Enter your name.")]
        [StringLength(100, ErrorMessage = "Keep your name under 100 characters.")]
        [Display(Name = "Your name")]
        public string Name { get; set; } = "";

        [Required(ErrorMessage = "Enter your email so we can reply.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        [Display(Name = "Email")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Choose what your message is about.")]
        [Display(Name = "What is it about?")]
        public string Topic { get; set; } = "";

        [Required(ErrorMessage = "Write your message.")]
        [StringLength(1000, MinimumLength = 10, ErrorMessage = "Write between 10 and 1,000 characters.")]
        [Display(Name = "Message")]
        public string Message { get; set; } = "";
    }

    public class AboutPageModel
    {
        public AboutSettings About { get; set; } = new();
        public ContactForm Form { get; set; } = new();
        public bool SignedIn { get; set; }

        // Where the contact form posts (preview default; real page uses /Me/About).
        public string PostUrl { get; set; } = "/Preview/About";
    }
}
