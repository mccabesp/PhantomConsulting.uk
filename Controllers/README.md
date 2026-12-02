# Controllers

- `HomeController.cs` holds the four-service catalogue and renders the home, service, about and contact pages. It validates contact submissions, prepares an email draft link without sending or storing it, and returns 404 for an unknown service. The address is read from `Contact:Email`; a missing or invalid address keeps the form unavailable.
