using System.ComponentModel.DataAnnotations;

namespace Bank.Api.Domain;

public class BankAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }
    public User User { get; set; } = default!;

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    [MaxLength(34)]
    public string Iban { get; set; } = default!;

    // ✅ store money as cents (avoid decimal/double issues)
    public long BalanceCents { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public List<AccountTransaction> Transactions { get; set; } = new();
}
