namespace Bank.Api.Domain;

public class IdempotencyRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // Unique per request from client
    public string Key { get; set; } = default!;

    // Optional: only allow same user to reuse key
    public Guid UserId { get; set; }

    // Store the response we returned before
    public int StatusCode { get; set; }
    public string ResponseJson { get; set; } = default!;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
