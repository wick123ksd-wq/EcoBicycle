using System.ComponentModel.DataAnnotations;

namespace EcoBicycle.ViewModels
{
    public class AdminStationListItemViewModel
    {
        public string IdTram { get; set; } = string.Empty;
        public string TenTram { get; set; } = string.Empty;
        public string DiaChi { get; set; } = string.Empty;
        public int SucChua { get; set; }
        public int SoXe { get; set; }
        public string TrangThai { get; set; } = string.Empty;
    }

    public class AdminStationViewModel
    {
        public string IdTram { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tên trạm.")]
        [StringLength(100, ErrorMessage = "Tên trạm không được vượt quá 100 ký tự.")]
        public string TenTram { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập địa chỉ trạm.")]
        [StringLength(255, ErrorMessage = "Địa chỉ không được vượt quá 255 ký tự.")]
        public string DiaChi { get; set; } = string.Empty;

        [Range(0, int.MaxValue, ErrorMessage = "Sức chứa phải là số nguyên không âm.")]
        public int SucChua { get; set; }

        public int SoXeHienTai { get; set; }
    }
}
