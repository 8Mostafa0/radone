using RadOne.Domain.Primitives;

namespace RadOne.Domain.Entities;

public class User : Entity
{
    public string Username { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public bool IsSystemAdmin { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;

    private User() { }

    public static User Create(string username, string displayName, string passwordHash, bool isSystemAdmin = false)
    {
        if (string.IsNullOrWhiteSpace(username))
            throw new DomainException(Errors.ErrorCodes.NotAuthorized, "نام کاربری الزامی است.");
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException(Errors.ErrorCodes.NotAuthorized, "رمز عبور الزامی است.");

        return new User
        {
            Username = username.Trim().ToLowerInvariant(),
            DisplayName = displayName.Trim(),
            PasswordHash = passwordHash,
            IsSystemAdmin = isSystemAdmin
        };
    }

    public void Deactivate()
    {
        IsActive = false;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
