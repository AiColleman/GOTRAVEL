using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DMGoTravel.Infrastructure.Persistence;

/// <summary>
/// Crea la primera cuenta administrativa en entornos productivos a partir de variables de entorno
/// (AdminBootstrap__Email, AdminBootstrap__Password, AdminBootstrap__FullName).
/// Es idempotente: si el correo ya existe no modifica la cuenta ni su contraseña.
/// </summary>
public static class AdminBootstrapper
{
    public const string SectionName = "AdminBootstrap";
    public const int MinimumPasswordLength = 12;

    public static async Task EnsureAdminAsync(
        IServiceProvider services,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        var section = configuration.GetSection(SectionName);
        var email = section["Email"]?.Trim();
        var password = section["Password"];
        var fullName = section["FullName"]?.Trim();

        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "AdminBootstrap incompleto: se requieren {Section}:Email y {Section}:Password. No se creó el administrador.",
                SectionName,
                SectionName);
            return;
        }

        if (password.Length < MinimumPasswordLength)
        {
            logger.LogWarning(
                "AdminBootstrap:Password debe tener al menos {Length} caracteres. No se creó el administrador.",
                MinimumPasswordLength);
            return;
        }

        var db = services.GetRequiredService<ApplicationDbContext>();
        var normalizedEmail = email.ToUpperInvariant();

        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            logger.LogInformation("AdminBootstrap: la cuenta administrativa ya existe; no se realizan cambios.");
            return;
        }

        var passwordHasher = services.GetRequiredService<IPasswordHasher>();
        var admin = User.CreateAdmin(
            email,
            passwordHasher.Hash(password),
            string.IsNullOrWhiteSpace(fullName) ? "Administrador DMGOTRAVEL" : fullName);

        db.Users.Add(admin);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("AdminBootstrap: cuenta administrativa inicial creada correctamente.");
    }
}
