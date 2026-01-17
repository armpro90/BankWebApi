namespace Bank.Api.Domain;

//arandzin file sarqi , amen class petqa arandzin file-um lini, u lav klini folder-nerov arandznacnes
public enum TxType
{
    Deposit = 1,
    Withdraw = 2,
    TransferIn = 3,
    TransferOut = 4
}

public class AccountTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid AccountId { get; set; }
    public BankAccount Account { get; set; } = default!;

    public TxType Type { get; set; }

    // positive for incoming, negative for outgoing
    public long AmountCents { get; set; }

    public string Description { get; set; } = "";  // sra poxaren string.Empty

    public Guid? CorrelationId { get; set; } // links both sides of transfer

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
