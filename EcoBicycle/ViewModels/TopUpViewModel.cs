using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace EcoBicycle.ViewModels
{
    public class TopUpViewModel : IValidatableObject
    {
        [Range(typeof(decimal), "1", "999999999999999", ErrorMessage = "Enter a positive amount in VND.")]
        public decimal Amount { get; set; }

        [BindNever]
        public decimal WalletBalance { get; set; }

        [BindNever]
        public bool WasSimulated { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (decimal.Truncate(Amount) != Amount)
                yield return new ValidationResult("Enter a whole-VND amount.", new[] { nameof(Amount) });
        }
    }
}
