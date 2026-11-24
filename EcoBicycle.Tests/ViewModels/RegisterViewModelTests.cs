using System.ComponentModel.DataAnnotations;
using EcoBicycle.ViewModels;
using Xunit;

namespace EcoBicycle.Tests.ViewModels
{
    public class RegisterViewModelTests
    {
        [Fact]
        public void MaximumDatabaseColumnLengths_AreValid()
        {
            var model = CreateValidModel(
                fullName: new string('N', 100),
                email: CreateEmailOfLength(255),
                phone: new string('1', 20));

            Assert.Empty(Validate(model));
        }

        [Fact]
        public void ValuesExceedingDatabaseColumnLengths_AreInvalid()
        {
            var model = CreateValidModel(
                fullName: new string('N', 101),
                email: CreateEmailOfLength(256),
                phone: new string('1', 21));

            var errors = Validate(model);

            Assert.Contains(errors, error => error.MemberNames.Contains(nameof(RegisterViewModel.FullName)));
            Assert.Contains(errors, error => error.MemberNames.Contains(nameof(RegisterViewModel.Email)));
            Assert.Contains(errors, error => error.MemberNames.Contains(nameof(RegisterViewModel.SoDienThoai)));
        }

        [Fact]
        public void RequiredAndEmailValidation_ArePreserved()
        {
            var model = CreateValidModel(fullName: string.Empty, email: "not-an-email", phone: string.Empty);

            var errors = Validate(model);

            Assert.Contains(errors, error => error.MemberNames.Contains(nameof(RegisterViewModel.FullName)));
            Assert.Contains(errors, error => error.MemberNames.Contains(nameof(RegisterViewModel.Email)));
            Assert.Contains(errors, error => error.MemberNames.Contains(nameof(RegisterViewModel.SoDienThoai)));
        }

        private static RegisterViewModel CreateValidModel(string fullName, string email, string phone) => new()
        {
            FullName = fullName,
            Email = email,
            SoDienThoai = phone,
            Password = "test-password",
            ConfirmPassword = "test-password"
        };

        private static List<ValidationResult> Validate(RegisterViewModel model)
        {
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
            return results;
        }

        private static string CreateEmailOfLength(int length)
        {
            const string localPart = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
            var domain = string.Join('.', new string('b', 63), new string('c', 63), new string('d', 62));
            var email = $"{localPart}@{domain}";
            return email + new string('e', length - email.Length);
        }
    }
}
