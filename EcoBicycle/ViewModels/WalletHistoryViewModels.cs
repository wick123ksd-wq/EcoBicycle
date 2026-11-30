namespace EcoBicycle.ViewModels;

public sealed class WalletHistoryIndexViewModel
{
    public decimal WalletBalance { get; init; }
    public DateTime WalletUpdatedAt { get; init; }
    public decimal OutstandingDebt { get; init; }
    public WalletHistoryPage<WalletTransactionItemViewModel> Transactions { get; init; } = new();
    public WalletHistoryPage<WalletDebtItemViewModel> Debts { get; init; } = new();
    public WalletHistoryPage<WalletDebtRepaymentItemViewModel> Repayments { get; init; } = new();
    public WalletHistoryPage<WalletTopUpRequestItemViewModel> TopUpRequests { get; init; } = new();
}

public sealed class WalletHistoryPage<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int PageNumber { get; init; } = 1;
    public int TotalPages { get; init; } = 1;
    public int TotalItems { get; init; }
    public bool HasPreviousPage => PageNumber > 1;
    public bool HasNextPage => PageNumber < TotalPages;
}

public sealed class WalletHistoryPagerViewModel
{
    public string PageParameter { get; init; } = string.Empty;
    public int CurrentPage { get; init; }
    public int TotalPages { get; init; }
    public int TransactionPage { get; init; }
    public int DebtPage { get; init; }
    public int RepaymentPage { get; init; }
    public int RequestPage { get; init; }
}

public sealed class WalletTransactionItemViewModel
{
    public string TransactionId { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? RelatedRentalId { get; init; }
    public string? BicycleName { get; init; }
    public string? TopUpReference { get; set; }
    public decimal? ReturnFee { get; set; }
    public decimal? WalletPaidForReturn { get; set; }
    public decimal? DebtCreatedForReturn { get; set; }
    public bool ReturnBreakdownAvailable { get; set; }
}

public sealed class WalletDebtItemViewModel
{
    public string DebtId { get; init; } = string.Empty;
    public decimal OriginalAmount { get; init; }
    public decimal AmountPaid { get; init; }
    public decimal RemainingAmount { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public string? RelatedRentalId { get; init; }
    public string? BicycleName { get; init; }
}

public sealed class WalletDebtRepaymentItemViewModel
{
    public string RepaymentId { get; init; } = string.Empty;
    public string DebtId { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public DateTime PaidAt { get; init; }
    public string LedgerStatus { get; init; } = string.Empty;
    public string? RelatedRentalId { get; init; }
    public string? BicycleName { get; init; }
}

public sealed class WalletTopUpRequestItemViewModel
{
    public string RequestId { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string TransferReference { get; init; } = string.Empty;
    public string? CustomerBankReference { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
}
