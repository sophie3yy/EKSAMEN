using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace SystemLoginn;

public class AccountService(AppDbContext db, PasswordHasher hasher)
{
    public async Task NewAccountAsync(string username, string password, bool isAdmin = false, string email = "")
    {
        var (salt, saltedPasswordHash) = hasher.Hash(password);

        db.Add(new Account
        {
            Username = username,
            Salt = salt,
            SaltedPasswordHash = saltedPasswordHash,
            isAdmin = isAdmin,
            Email = email
        });

        await db.SaveChangesAsync();
    }

    public async Task<(bool Success, string Message, bool NeedsReset, string? ResetTokenForDemo)> TryLoginAsync(
        string username, string password)
    {
        username = (username ?? "").Trim();

        if (string.IsNullOrWhiteSpace(username))
            return (false, "Indtast brugernavn.", false, null);

        var account = await db.Accounts.FirstOrDefaultAsync(a => a.Username == username);
        if (account == null)
            return (false, "Brugernavn findes ikke.", false, null);

        if (account.LockoutUntil != null && account.LockoutUntil > DateTimeOffset.Now)
            return (false, "Account er låst. Tjek din mail og lav en ny kode.", true, null);

        var ok = hasher.PasswordCorrect(password ?? "", account.Salt, account.SaltedPasswordHash);
        if (ok)
        {
            account.FailedLoginCount = 0;
            account.LockoutUntil = null;
            await db.SaveChangesAsync();
            return (true, "Login OK.", false, null);
        }

        account.FailedLoginCount++;

        if (account.FailedLoginCount >= 3)
        {
            account.LockoutUntil = DateTimeOffset.Now.AddMinutes(15);

            var token = CreateResetToken(account);

            await db.SaveChangesAsync();
            return (false, "3 forkerte forsøg. Tjek din mail og lav en ny kode.", true, token);
        }

        await db.SaveChangesAsync();
        return (false, $"Forkert kode. Forsøg: {account.FailedLoginCount}/3", false, null);
    }

    private string CreateResetToken(Account account)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        account.ResetTokenHash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        account.ResetTokenExpires = DateTimeOffset.Now.AddMinutes(10);
        return token;
    }
}

public class PasswordHasher(int saltLength = 16, int hashIterations = 600_000)
{
    public bool PasswordCorrect(string password, byte[] salt, byte[] saltedPasswordHash)
        => CryptographicOperations.FixedTimeEquals(Hash(salt, password), saltedPasswordHash);

    private byte[] Hash(byte[] salt, string password)
    {
        return Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            hashIterations,
            HashAlgorithmName.SHA256,
            32
        );
    }

    public (byte[] Salt, byte[] Hash) Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(saltLength);
        return (salt, Hash(salt, password));
    }
}

public class AppDbContext(string dbPath = "database.sqlite") : DbContext
{
    public DbSet<Account> Accounts { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlite($"Data Source={dbPath}");
}

public class Account
{
    [Key] public string Username { get; set; } = "";

    public byte[] Salt { get; set; } = Array.Empty<byte>();
    public byte[] SaltedPasswordHash { get; set; } = Array.Empty<byte>();

    public bool isAdmin { get; set; }

    public string Email { get; set; } = "";
    public int FailedLoginCount { get; set; } = 0;
    public DateTimeOffset? LockoutUntil { get; set; }

    public byte[]? ResetTokenHash { get; set; }
    public DateTimeOffset? ResetTokenExpires { get; set; }
}
