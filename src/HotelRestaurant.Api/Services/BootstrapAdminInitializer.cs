using System.Net.Mail;
using HotelRestaurant.Core.Entities;
using HotelEntity = HotelRestaurant.Core.Entities.Hotel;
using HotelRestaurant.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HotelRestaurant.Api.Services;

public static class BootstrapAdminInitializer
{
    public static async Task InitializeAsync(
        AppDbContext context,
        IConfigurationSection configuration,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        var emailValue = configuration["Email"];
        var password = configuration["Password"];
        var fullNameValue = configuration["FullName"];
        var configuredUserName = configuration["UserName"];

        if (string.IsNullOrWhiteSpace(emailValue) &&
            string.IsNullOrWhiteSpace(password) &&
            string.IsNullOrWhiteSpace(fullNameValue) &&
            string.IsNullOrWhiteSpace(configuredUserName))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(emailValue) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(fullNameValue))
        {
            throw new InvalidOperationException(
                "Bootstrap admin setup requires BootstrapAdmin__Email, BootstrapAdmin__Password, and BootstrapAdmin__FullName.");
        }

        var email = emailValue.Trim().ToLowerInvariant();
        if (!MailAddress.TryCreate(email, out var parsedEmail) ||
            parsedEmail is null ||
            !string.Equals(parsedEmail.Address, email, StringComparison.OrdinalIgnoreCase) ||
            email.Length > 150)
        {
            throw new InvalidOperationException("BootstrapAdmin__Email must be a valid email address.");
        }

        if (password.Length < 12)
        {
            throw new InvalidOperationException("BootstrapAdmin__Password must be at least 12 characters.");
        }

        var fullName = fullNameValue.Trim();
        if (fullName.Length == 0 || fullName.Length > 200)
        {
            throw new InvalidOperationException("BootstrapAdmin__FullName must contain 1 to 200 characters.");
        }

        if (await context.ApplicationUsers.AnyAsync(
                user => user.Role == "SuperAdmin",
                cancellationToken))
        {
            logger.LogInformation("A SuperAdmin already exists; bootstrap admin creation was skipped.");
            return;
        }

        if (await context.ApplicationUsers.AnyAsync(
                user => user.Email.ToLower() == email,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "The bootstrap admin email is already assigned to a non-SuperAdmin account.");
        }

        var userName = configuredUserName?.Trim();
        if (string.IsNullOrWhiteSpace(userName))
        {
            userName = email[..email.IndexOf('@')];
        }

        if (userName.Length > 100)
        {
            throw new InvalidOperationException("BootstrapAdmin__UserName must be no more than 100 characters.");
        }

        if (await context.ApplicationUsers.AnyAsync(
                user => user.UserName == userName,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "The bootstrap admin username is already in use. Set a unique BootstrapAdmin__UserName.");
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var company = await context.Companies
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (company is null)
        {
            company = new Company
            {
                Name = "Initial Setup Company",
                LegalRegistrationNumber = "INITIAL-SETUP",
                Address = "Update this address",
                City = "Update this city",
                Country = "Update this country",
                Phone = "0000000000",
                Email = "setup@example.invalid",
                IsActive = true
            };
            context.Companies.Add(company);
            await context.SaveChangesAsync(cancellationToken);
        }

        var hotel = await context.Hotels
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (hotel is null)
        {
            hotel = new HotelEntity
            {
                CompanyId = company.Id,
                Name = "Initial Setup Hotel",
                Address = "Update this address",
                City = "Update this city",
                Country = "Update this country",
                Phone = "0000000000",
                Email = "setup@example.invalid",
                Rating = 0
            };
            context.Hotels.Add(hotel);
            await context.SaveChangesAsync(cancellationToken);
        }

        var user = new ApplicationUser
        {
            UserName = userName,
            FullName = fullName,
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            Role = "SuperAdmin",
            HotelId = hotel.Id,
            CompanyId = hotel.CompanyId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        context.ApplicationUsers.Add(user);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Bootstrap SuperAdmin account created successfully.");
    }
}
