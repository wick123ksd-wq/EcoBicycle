using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcoBicycle.Models
{
    public class ViDienTu
    {
        [Key]
        [Column("id_vi", TypeName = "varchar(36)")]
        public string IdVi { get; set; } = null!;

        [Required]
        [Column("id_tai_khoan", TypeName = "varchar(36)")]
        public string IdTaiKhoan { get; set; } = null!;

        [Required]
        [Column("so_du_kha_dung", TypeName = "decimal(15,0)")]
        public decimal SoDuKhaDung { get; set; }

        [Required]
        [Column("ngay_cap_nhat", TypeName = "datetime")]
        public DateTime NgayCapNhat { get; set; }

        // Navigation properties
        public TaiKhoan TaiKhoan { get; set; } = null!;
        public ICollection<GiaoDichVi> GiaoDichVis { get; set; } = new List<GiaoDichVi>();
    }
}
