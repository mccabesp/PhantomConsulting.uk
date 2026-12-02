using System.ComponentModel.DataAnnotations;

namespace PhantomConsulting.Models;

// Server-side validation remains effective even when the visitor has JavaScript disabled.
// Length limits also keep the generated email draft reasonably small.
public class ContactForm
{
    [Required, StringLength(100)]
    [Display(Name = "Your name")]
    public string Name { get; set; } = "";

    [Required, EmailAddress, StringLength(254)]
    [Display(Name = "Email address")]
    public string Email { get; set; } = "";

    [StringLength(100)]
    [Display(Name = "Company (optional)")]
    public string? Company { get; set; }

    [Required, StringLength(2000, MinimumLength = 10)]
    [Display(Name = "How can I help?")]
    public string Message { get; set; } = "";
}

// The prepared email is shown only after a valid submission and is never sent by the server.
public class ContactPage
{
    public ContactForm Form { get; set; } = new();
    public bool IsConfigured { get; set; }
    public string? MailtoLink { get; set; }
}
