namespace PhantomConsulting.Models;

// These records keep the home-page summaries and detail pages in sync.
public record ServiceSection(string Title, string Description);

public record Service(
    string Slug,
    string Number,
    string Title,
    string ShortDescription,
    string Introduction,
    string Tagline,
    string[] Capabilities,
    ServiceSection[] Sections);
