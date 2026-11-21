using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class SuCo
    {
        [Key]
        [Column("id_su_co", TypeName = "varchar(36)")]
        public string IdSuCo { get; set; } = null!;

        [Required]
        [Column("id_xe", TypeName = "varchar(36)")]
        public string IdXe { get; set; } = null!;

        [Column("id_phieu_thue", TypeName = "varchar(36)")]
        public string? IdPhieuThue { get; set; }

        [Required]
        [Column("id_nhan_vien_ghi_nhan", TypeName = "varchar(36)")]
        public string IdNhanVienGhiNhan { get; set; } = null!;

        [Required]
        [Column("loai_su_co", TypeName = "varchar(50)")]
        public string LoaiSuCo { get; set; } = null!;

        [Required]
        [Column("mo_ta", TypeName = "nvarchar(1000)")]
        public string MoTa { get; set; } = null!;

        [Required]
        [Column("trang_thai", TypeName = "varchar(20)")]
        public string TrangThai { get; set; } = null!;

        [Required]
        [Column("thoi_gian_tao", TypeName = "datetime")]
        public DateTime ThoiGianTao { get; set; }

        public XeDap XeDap { get; set; } = null!;
        public PhieuThue? PhieuThue { get; set; }
        public TaiKhoan NhanVienGhiNhan { get; set; } = null!;
    }
}
