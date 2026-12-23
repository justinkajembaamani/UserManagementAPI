using System.Collections.Concurrent;
using System.Net.Mail;
using UserManagementAPI.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Pipeline demandé à l'Activité 3 : ErrorHandling -> TokenAuth -> Logging
app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseMiddleware<TokenAuthenticationMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();

var users = new ConcurrentDictionary<int, User>();
var nextId = 0;

app.MapGet("/api/users", (int page = 1, int pageSize = 50) =>
{
    if (page < 1 || pageSize is < 1 or > 200)
        return Results.BadRequest(new { message = "Query parameters 'page' (>= 1) and 'pageSize' (1..200) are invalid." });

    var items = users.Values
        .OrderBy(u => u.Id)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .ToList();

    return Results.Ok(new { page, pageSize, total = users.Count, items });
});

app.MapGet("/api/users/{id:int}", (int id) =>
{
    if (id <= 0)
        return Results.BadRequest(new { message = "User ID must be a positive integer." });

    return users.TryGetValue(id, out var user)
        ? Results.Ok(user)
        : Results.NotFound(new { message = $"User {id} not found." });
});

app.MapPost("/api/users", (CreateUserRequest? request) =>
{
    if (request is null)
        return Results.BadRequest(new { message = "Request body is required." });

    var validationError = ValidateUserInput(request.FullName, request.Email);
    if (validationError is not null)
        return Results.BadRequest(new { message = validationError });

    var normalizedEmail = request.Email.Trim().ToLowerInvariant();
    if (users.Values.Any(u => u.Email.Equals(normalizedEmail, StringComparison.OrdinalIgnoreCase)))
        return Results.Conflict(new { message = "A user with this email already exists." });

    var id = Interlocked.Increment(ref nextId);
    var department = string.IsNullOrWhiteSpace(request.Department) ? "General" : request.Department.Trim();
    var user = new User(id, request.FullName.Trim(), normalizedEmail, department);

    return users.TryAdd(id, user)
        ? Results.Created($"/api/users/{user.Id}", user)
        : Results.Conflict(new { message = "Unable to create user due to a conflict." });
});

app.MapPut("/api/users/{id:int}", (int id, UpdateUserRequest? request) =>
{
    if (id <= 0)
        return Results.BadRequest(new { message = "User ID must be a positive integer." });

    if (request is null)
        return Results.BadRequest(new { message = "Request body is required." });

    if (!users.TryGetValue(id, out var existing))
        return Results.NotFound(new { message = $"User {id} not found." });

    var validationError = ValidateUserInput(request.FullName, request.Email);
    if (validationError is not null)
        return Results.BadRequest(new { message = validationError });

    var normalizedEmail = request.Email.Trim().ToLowerInvariant();
    if (users.Values.Any(u => u.Id != id && u.Email.Equals(normalizedEmail, StringComparison.OrdinalIgnoreCase)))
        return Results.Conflict(new { message = "Another user already uses this email." });

    var updated = existing with
    {
        FullName = request.FullName.Trim(),
        Email = normalizedEmail,
        Department = string.IsNullOrWhiteSpace(request.Department) ? existing.Department : request.Department.Trim()
    };

    users[id] = updated;
    return Results.Ok(updated);
});

app.MapDelete("/api/users/{id:int}", (int id) =>
{
    if (id <= 0)
        return Results.BadRequest(new { message = "User ID must be a positive integer." });

    return users.TryRemove(id, out _)
        ? Results.NoContent()
        : Results.NotFound(new { message = $"User {id} not found." });
});

app.Run();

static string? ValidateUserInput(string? fullName, string? email)
{
    if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length < 2)
        return "FullName must contain at least 2 characters.";

    if (string.IsNullOrWhiteSpace(email))
        return "Email is required.";

    try
    {
        var addr = new MailAddress(email.Trim());
        if (addr.Address != email.Trim() || !addr.Host.Contains('.'))
            return "Email format is invalid.";
    }
    catch
    {
        return "Email format is invalid.";
    }

    return null;
}

record User(int Id, string FullName, string Email, string Department);
record CreateUserRequest(string? FullName, string? Email, string? Department);
record UpdateUserRequest(string? FullName, string? Email, string? Department);