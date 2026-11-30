using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace EcoBicycle.ViewModels
{
    public sealed class BankTransferIndexViewModel
    {
        public decimal WalletBalance { get; set; }
        public string BankName { get; set; } = string.Empty;
        public string BeneficiaryName { get; set; } = string.Empty;
        public string AccountNumber { get; set; } = string.Empty;
        public string? QrImageUrl { get; set; }
        public bool IsBankConfigured { get; set; }
        public BankTransferRequestFormViewModel Form { get; set; } = new();
        public IReadOnlyList<BankTransferHistoryItemViewModel> Requests { get; set; } = [];
    }

    public sealed class BankTransferRequestFormViewModel : IValidatableObject
    {
        [Range(typeof(decimal), "1", "999999999999999", ErrorMessage = "Enter an amount from 1 to 999,999,999,999,999 VND.")]
        public decimal Amount { get; set; }

        [StringLength(100)]
        public string? BankTransactionReference { get; set; }

        public IFormFile? PaymentSlip { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (decimal.Truncate(Amount) != Amount)
                yield return new ValidationResult("Amount must be a whole number of VND.", [nameof(Amount)]);
        }
    }

    public sealed class BankTransferHistoryItemViewModel
    {
        public string RequestId { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string TransferReference { get; set; } = string.Empty;
        public string? BankTransactionReference { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? RejectionReason { get; set; }
        public System.DateTime CreatedAt { get; set; }
        public bool HasEvidence { get; set; }
    }

    public sealed class UploadBankTransferEvidenceViewModel
    {
        [StringLength(100)]
        public string? BankTransactionReference { get; set; }

        [Required]
        public IFormFile? PaymentSlip { get; set; }
    }

    public sealed class AdminPendingTopUpViewModel
    {
        public string RequestId { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerEmail { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string TransferReference { get; set; } = string.Empty;
        public string? CustomerBankTransactionReference { get; set; }
        public string? EvidenceUrl { get; set; }
        public System.DateTime CreatedAt { get; set; }
    }

    public sealed class ApproveBankTransferViewModel
    {
        [BindNever]
        public string RequestId { get; set; } = string.Empty;

        [BindNever]
        public string CustomerName { get; set; } = string.Empty;

        [BindNever]
        public decimal Amount { get; set; }

        [BindNever]
        public string TransferReference { get; set; } = string.Empty;

        [BindNever]
        public string? CustomerBankTransactionReference { get; set; }

        [BindNever]
        public string? EvidenceUrl { get; set; }

        [StringLength(64)]
        public string? EvidenceSnapshot { get; set; }

        [Required]
        [StringLength(100)]
        public string BankTransactionReference { get; set; } = string.Empty;

        public bool ConfirmedFundsReceived { get; set; }
    }

    public sealed class RejectBankTransferViewModel
    {
        [Required]
        [StringLength(500)]
        public string Reason { get; set; } = string.Empty;
    }
}
