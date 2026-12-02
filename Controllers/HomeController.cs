using System.Net.Mail;
using Microsoft.AspNetCore.Mvc;
using PhantomConsulting.Models;

namespace PhantomConsulting.Controllers;

public class HomeController(IConfiguration configuration) : Controller
{
    // A single catalogue supplies both the cards and their linked service pages.
    private static readonly Service[] Services =
    [
        new("ai-development", "01", "AI development",
            "Turn the potential of AI into practical tools that work for your business.",
            "Make AI useful, not just interesting.",
            "From the first idea to a thoughtful implementation, I help businesses explore and build AI-powered experiences that solve real problems.",
            ["Generative AI", "AI agents", "Retrieval & search", "Prototyping & evaluation"],
            [
                new("Start with the problem", "Together we identify where AI can make a meaningful difference, assess feasibility and shape a focused prototype before committing to a larger build."),
                new("Build with context", "Bring useful information into AI experiences with retrieval-augmented generation, search and carefully designed prompts. Develop agentic workflows where they genuinely add value."),
                new("Evaluate and improve", "Test outputs against real scenarios, consider security and responsible use, and refine the experience so it can fit into your existing ways of working.")
            ]),
        new("web-development", "02", "Web development",
            "Clear, responsive websites and web applications built around your users.",
            "A better experience, on every screen.",
            "Whether you need a customer-facing application or a robust internal platform, I create responsive web solutions with clarity and maintainability in mind.",
            ["Web applications", "APIs & integrations", "Responsive interfaces", "Modernisation"],
            [
                new("Designed around people", "Start with what your users need to achieve, then turn those needs into straightforward, accessible interfaces that work across devices."),
                new("Built for the real world", "Develop web applications and APIs using technologies including ASP.NET Core, C#, Blazor and React, integrating with the systems and data your business relies on."),
                new("Ready to evolve", "Apply clean architecture, testing and maintainable development practices so your application has a strong foundation for future change.")
            ]),
        new("app-development", "03", "App development",
            "Thoughtful applications that bring your ideas to life across devices.",
            "Useful applications, built with purpose.",
            "From an early concept to a working product, I help turn business requirements into intuitive applications that make everyday tasks easier.",
            ["Cross-platform apps", "Product prototypes", "Business applications", "Connected experiences"],
            [
                new("Shape the right solution", "Clarify the problem, prioritise the essential features and choose an approach that suits your users, devices and budget."),
                new("Create a connected experience", "Build applications that connect to the services and data they need, using technologies such as .NET MAUI where appropriate."),
                new("Improve through feedback", "Develop in manageable stages, test with real scenarios and use feedback to guide the next useful improvement.")
            ]),
        new("cloud-architecture", "04", "Cloud & architecture",
            "Build a solid foundation for secure, scalable and maintainable software.",
            "Strong foundations for what comes next.",
            "Good architecture makes change easier. I help businesses plan, develop and modernise cloud solutions with a practical eye on their long-term needs.",
            ["Azure architecture", "Cloud modernisation", "DevOps & delivery", "Technical guidance"],
            [
                new("Plan with confidence", "Explore your requirements and existing systems to define a pragmatic technical direction, whether you are starting afresh or evolving an established platform."),
                new("Design for change", "Use cloud-native patterns and Microsoft Azure services where appropriate, considering security, reliability, scalability and operational needs from the outset."),
                new("Deliver sustainably", "Support repeatable delivery with infrastructure as code, automated testing and CI/CD, helping teams release changes with greater confidence.")
            ])
    ];

    public IActionResult Index() => View(Services);

    [HttpGet("/services/{slug}")]
    public IActionResult Service(string slug)
    {
        // Looking up the same catalogue used by the home page prevents broken detail links.
        var service = Services.FirstOrDefault(item =>
            string.Equals(item.Slug, slug, StringComparison.OrdinalIgnoreCase));
        return service is null ? NotFound() : View(service);
    }

    [HttpGet("/about")]
    public IActionResult About() => View();

    [HttpGet("/contact")]
    public IActionResult Contact() => View(new ContactPage { IsConfigured = ContactEmail() is not null });

    [HttpPost("/contact")]
    [ValidateAntiForgeryToken]
    public IActionResult Contact([Bind(Prefix = "Form")] ContactForm form)
    {
        // Bind only visitor-editable fields: configuration and draft links are always server-owned.
        var address = ContactEmail();
        var page = new ContactPage { Form = form, IsConfigured = address is not null };
        if (address is null)
        {
            ModelState.AddModelError("", "The contact form is not configured yet.");
        }

        if (!ModelState.IsValid)
        {
            return View(page);
        }

        // A mailto link lets the visitor review and send the message in their own email app.
        // The application does not send, store, or claim to have received the message.
        var subject = Uri.EscapeDataString("Website enquiry from " + page.Form.Name);
        var body = Uri.EscapeDataString(
            $"Name: {page.Form.Name}\r\nEmail: {page.Form.Email}\r\nCompany: {page.Form.Company}\r\n\r\n{page.Form.Message}");
        var recipient = Uri.EscapeDataString(address!).Replace("%40", "@", StringComparison.OrdinalIgnoreCase);
        page.MailtoLink = $"mailto:{recipient}?subject={subject}&body={body}";
        return View(page);
    }

    // The exception handler re-executes the original HTTP method, including POST requests.
    [Route("/error")]
    public IActionResult Error() => Problem(statusCode: 500);

    // An empty or malformed address must never look like a working contact destination.
    private string? ContactEmail()
    {
        var value = configuration["Contact:Email"]?.Trim();
        return MailAddress.TryCreate(value, out var address) &&
               string.Equals(value, address.Address, StringComparison.OrdinalIgnoreCase)
            ? address.Address
            : null;
    }
}
