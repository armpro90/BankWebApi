namespace Bank.Api.Dtos;

public record TransferDto(string ToIban, long AmountCents, string? Description);
