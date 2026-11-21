IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
CREATE TABLE [CHINH_SACH_GIA_THUE] (
    [id_chinh_sach] varchar(36) NOT NULL,
    [don_gia_gio] decimal(15,0) NOT NULL,
    [ngay_bat_dau] datetime NOT NULL,
    [ngay_ket_thuc] datetime NULL,
    CONSTRAINT [PK_CHINH_SACH_GIA_THUE] PRIMARY KEY ([id_chinh_sach])
);

CREATE TABLE [TAI_KHOAN] (
    [id_tai_khoan] varchar(36) NOT NULL,
    [ho_ten] nvarchar(100) NOT NULL,
    [email] varchar(255) NOT NULL,
    [mat_khau_ma_hoa] varchar(255) NOT NULL,
    [so_dien_thoai] varchar(20) NULL,
    [vai_tro] varchar(20) NOT NULL,
    [trang_thai] varchar(20) NOT NULL,
    [ngay_tao] datetime NOT NULL,
    CONSTRAINT [PK_TAI_KHOAN] PRIMARY KEY ([id_tai_khoan])
);

CREATE TABLE [TRAM_XE] (
    [id_tram] varchar(36) NOT NULL,
    [ten_tram] nvarchar(100) NOT NULL,
    [dia_chi] nvarchar(255) NOT NULL,
    [suc_chua] int NOT NULL,
    [trang_thai] varchar(20) NOT NULL,
    CONSTRAINT [PK_TRAM_XE] PRIMARY KEY ([id_tram]),
    CONSTRAINT [CK_TRAM_XE_SUC_CHUA_NONNEGATIVE] CHECK ([suc_chua] >= 0)
);

CREATE TABLE [VI_DIEN_TU] (
    [id_vi] varchar(36) NOT NULL,
    [id_tai_khoan] varchar(36) NOT NULL,
    [so_du_kha_dung] decimal(15,0) NOT NULL DEFAULT 0.0,
    [ngay_cap_nhat] datetime NOT NULL,
    CONSTRAINT [PK_VI_DIEN_TU] PRIMARY KEY ([id_vi]),
    CONSTRAINT [FK_VI_DIEN_TU_TAI_KHOAN_id_tai_khoan] FOREIGN KEY ([id_tai_khoan]) REFERENCES [TAI_KHOAN] ([id_tai_khoan])
);

CREATE TABLE [XE_DAP] (
    [id_xe] varchar(36) NOT NULL,
    [id_tram] varchar(36) NOT NULL,
    [ma_qr] varchar(255) NOT NULL,
    [ten_xe] nvarchar(100) NOT NULL,
    [trang_thai] varchar(20) NOT NULL,
    CONSTRAINT [PK_XE_DAP] PRIMARY KEY ([id_xe]),
    CONSTRAINT [FK_XE_DAP_TRAM_XE_id_tram] FOREIGN KEY ([id_tram]) REFERENCES [TRAM_XE] ([id_tram])
);

CREATE TABLE [PHIEU_THUE] (
    [id_phieu_thue] varchar(36) NOT NULL,
    [id_tai_khoan] varchar(36) NOT NULL,
    [id_xe] varchar(36) NOT NULL,
    [id_chinh_sach] varchar(36) NOT NULL,
    [id_tram_nhan] varchar(36) NOT NULL,
    [id_tram_tra] varchar(36) NULL,
    [thoi_gian_bat_dau] datetime NOT NULL,
    [thoi_gian_ket_thuc] datetime NULL,
    [don_gia_ap_dung] decimal(15,0) NOT NULL,
    [chi_phi_thue_thuc_te] decimal(15,0) NULL,
    [trang_thai] varchar(20) NOT NULL,
    CONSTRAINT [PK_PHIEU_THUE] PRIMARY KEY ([id_phieu_thue]),
    CONSTRAINT [FK_PHIEU_THUE_CHINH_SACH_GIA_THUE_id_chinh_sach] FOREIGN KEY ([id_chinh_sach]) REFERENCES [CHINH_SACH_GIA_THUE] ([id_chinh_sach]),
    CONSTRAINT [FK_PHIEU_THUE_TAI_KHOAN_id_tai_khoan] FOREIGN KEY ([id_tai_khoan]) REFERENCES [TAI_KHOAN] ([id_tai_khoan]),
    CONSTRAINT [FK_PHIEU_THUE_TRAM_XE_id_tram_nhan] FOREIGN KEY ([id_tram_nhan]) REFERENCES [TRAM_XE] ([id_tram]),
    CONSTRAINT [FK_PHIEU_THUE_TRAM_XE_id_tram_tra] FOREIGN KEY ([id_tram_tra]) REFERENCES [TRAM_XE] ([id_tram]),
    CONSTRAINT [FK_PHIEU_THUE_XE_DAP_id_xe] FOREIGN KEY ([id_xe]) REFERENCES [XE_DAP] ([id_xe])
);

CREATE TABLE [GIAO_DICH_VI] (
    [id_giao_dich] varchar(36) NOT NULL,
    [id_vi] varchar(36) NOT NULL,
    [id_phieu_thue] varchar(36) NULL,
    [so_tien] decimal(15,0) NOT NULL,
    [loai_giao_dich] varchar(30) NOT NULL,
    [trang_thai] varchar(20) NOT NULL,
    [thoi_gian_tao] datetime NOT NULL,
    CONSTRAINT [PK_GIAO_DICH_VI] PRIMARY KEY ([id_giao_dich]),
    CONSTRAINT [FK_GIAO_DICH_VI_PHIEU_THUE_id_phieu_thue] FOREIGN KEY ([id_phieu_thue]) REFERENCES [PHIEU_THUE] ([id_phieu_thue]),
    CONSTRAINT [FK_GIAO_DICH_VI_VI_DIEN_TU_id_vi] FOREIGN KEY ([id_vi]) REFERENCES [VI_DIEN_TU] ([id_vi])
);

CREATE TABLE [KHOAN_NO] (
    [id_khoan_no] varchar(36) NOT NULL,
    [id_tai_khoan] varchar(36) NOT NULL,
    [id_phieu_thue] varchar(36) NOT NULL,
    [so_tien_ban_dau] decimal(15,0) NOT NULL,
    [so_tien_con_lai] decimal(15,0) NOT NULL,
    [trang_thai] varchar(20) NOT NULL,
    [ngay_tao] datetime NOT NULL,
    [ngay_thanh_toan] datetime NULL,
    CONSTRAINT [PK_KHOAN_NO] PRIMARY KEY ([id_khoan_no]),
    CONSTRAINT [CK_KHOAN_NO_SO_TIEN_BAN_DAU_POSITIVE] CHECK ([so_tien_ban_dau] > 0),
    CONSTRAINT [CK_KHOAN_NO_SO_TIEN_CON_LAI_RANGE] CHECK ([so_tien_con_lai] >= 0 AND [so_tien_con_lai] <= [so_tien_ban_dau]),
    CONSTRAINT [FK_KHOAN_NO_PHIEU_THUE_id_phieu_thue] FOREIGN KEY ([id_phieu_thue]) REFERENCES [PHIEU_THUE] ([id_phieu_thue]),
    CONSTRAINT [FK_KHOAN_NO_TAI_KHOAN_id_tai_khoan] FOREIGN KEY ([id_tai_khoan]) REFERENCES [TAI_KHOAN] ([id_tai_khoan])
);

CREATE TABLE [SU_CO] (
    [id_su_co] varchar(36) NOT NULL,
    [id_xe] varchar(36) NOT NULL,
    [id_phieu_thue] varchar(36) NULL,
    [id_nhan_vien_ghi_nhan] varchar(36) NOT NULL,
    [loai_su_co] varchar(50) NOT NULL,
    [mo_ta] nvarchar(1000) NOT NULL,
    [trang_thai] varchar(20) NOT NULL,
    [thoi_gian_tao] datetime NOT NULL,
    CONSTRAINT [PK_SU_CO] PRIMARY KEY ([id_su_co]),
    CONSTRAINT [FK_SU_CO_PHIEU_THUE_id_phieu_thue] FOREIGN KEY ([id_phieu_thue]) REFERENCES [PHIEU_THUE] ([id_phieu_thue]),
    CONSTRAINT [FK_SU_CO_TAI_KHOAN_id_nhan_vien_ghi_nhan] FOREIGN KEY ([id_nhan_vien_ghi_nhan]) REFERENCES [TAI_KHOAN] ([id_tai_khoan]),
    CONSTRAINT [FK_SU_CO_XE_DAP_id_xe] FOREIGN KEY ([id_xe]) REFERENCES [XE_DAP] ([id_xe])
);

CREATE TABLE [YEU_CAU_HO_TRO] (
    [id_yeu_cau] varchar(36) NOT NULL,
    [id_khach_hang] varchar(36) NOT NULL,
    [id_nhan_vien_xu_ly] varchar(36) NULL,
    [id_phieu_thue] varchar(36) NULL,
    [chu_de] nvarchar(200) NOT NULL,
    [noi_dung] nvarchar(1000) NOT NULL,
    [trang_thai] varchar(20) NOT NULL,
    [thoi_gian_tao] datetime NOT NULL,
    [thoi_gian_giai_quyet] datetime NULL,
    CONSTRAINT [PK_YEU_CAU_HO_TRO] PRIMARY KEY ([id_yeu_cau]),
    CONSTRAINT [FK_YEU_CAU_HO_TRO_PHIEU_THUE_id_phieu_thue] FOREIGN KEY ([id_phieu_thue]) REFERENCES [PHIEU_THUE] ([id_phieu_thue]),
    CONSTRAINT [FK_YEU_CAU_HO_TRO_TAI_KHOAN_id_khach_hang] FOREIGN KEY ([id_khach_hang]) REFERENCES [TAI_KHOAN] ([id_tai_khoan]),
    CONSTRAINT [FK_YEU_CAU_HO_TRO_TAI_KHOAN_id_nhan_vien_xu_ly] FOREIGN KEY ([id_nhan_vien_xu_ly]) REFERENCES [TAI_KHOAN] ([id_tai_khoan])
);

CREATE TABLE [YEU_CAU_TRA_TAM_THOI] (
    [id_yeu_cau_tra] varchar(36) NOT NULL,
    [id_phieu_thue] varchar(36) NULL,
    [id_khach_hang] varchar(36) NOT NULL,
    [id_nhan_vien_xac_nhan] varchar(36) NULL,
    [dia_diem_de_xuat] nvarchar(255) NOT NULL,
    [trang_thai_xac_nhan] varchar(20) NOT NULL,
    [thoi_gian_yeu_cau] datetime NOT NULL,
    [thoi_gian_xac_nhan] datetime NULL,
    CONSTRAINT [PK_YEU_CAU_TRA_TAM_THOI] PRIMARY KEY ([id_yeu_cau_tra]),
    CONSTRAINT [FK_YEU_CAU_TRA_TAM_THOI_PHIEU_THUE_id_phieu_thue] FOREIGN KEY ([id_phieu_thue]) REFERENCES [PHIEU_THUE] ([id_phieu_thue]),
    CONSTRAINT [FK_YEU_CAU_TRA_TAM_THOI_TAI_KHOAN_id_khach_hang] FOREIGN KEY ([id_khach_hang]) REFERENCES [TAI_KHOAN] ([id_tai_khoan]),
    CONSTRAINT [FK_YEU_CAU_TRA_TAM_THOI_TAI_KHOAN_id_nhan_vien_xac_nhan] FOREIGN KEY ([id_nhan_vien_xac_nhan]) REFERENCES [TAI_KHOAN] ([id_tai_khoan])
);

CREATE TABLE [THANH_TOAN_NO] (
    [id_thanh_toan_no] varchar(36) NOT NULL,
    [id_khoan_no] varchar(36) NOT NULL,
    [id_giao_dich] varchar(36) NOT NULL,
    [so_tien] decimal(15,0) NOT NULL,
    [thoi_gian_thanh_toan] datetime NOT NULL,
    CONSTRAINT [PK_THANH_TOAN_NO] PRIMARY KEY ([id_thanh_toan_no]),
    CONSTRAINT [CK_THANH_TOAN_NO_SO_TIEN_POSITIVE] CHECK ([so_tien] > 0),
    CONSTRAINT [FK_THANH_TOAN_NO_GIAO_DICH_VI_id_giao_dich] FOREIGN KEY ([id_giao_dich]) REFERENCES [GIAO_DICH_VI] ([id_giao_dich]),
    CONSTRAINT [FK_THANH_TOAN_NO_KHOAN_NO_id_khoan_no] FOREIGN KEY ([id_khoan_no]) REFERENCES [KHOAN_NO] ([id_khoan_no])
);

CREATE INDEX [IX_GIAO_DICH_VI_id_phieu_thue] ON [GIAO_DICH_VI] ([id_phieu_thue]);

CREATE INDEX [IX_GIAO_DICH_VI_id_vi] ON [GIAO_DICH_VI] ([id_vi]);

CREATE UNIQUE INDEX [IX_KHOAN_NO_id_phieu_thue] ON [KHOAN_NO] ([id_phieu_thue]);

CREATE INDEX [IX_KHOAN_NO_id_tai_khoan] ON [KHOAN_NO] ([id_tai_khoan]);

CREATE INDEX [IX_PHIEU_THUE_id_chinh_sach] ON [PHIEU_THUE] ([id_chinh_sach]);

CREATE INDEX [IX_PHIEU_THUE_id_tai_khoan] ON [PHIEU_THUE] ([id_tai_khoan]);

CREATE INDEX [IX_PHIEU_THUE_id_tram_nhan] ON [PHIEU_THUE] ([id_tram_nhan]);

CREATE INDEX [IX_PHIEU_THUE_id_tram_tra] ON [PHIEU_THUE] ([id_tram_tra]);

CREATE INDEX [IX_PHIEU_THUE_id_xe] ON [PHIEU_THUE] ([id_xe]);

CREATE INDEX [IX_SU_CO_id_nhan_vien_ghi_nhan] ON [SU_CO] ([id_nhan_vien_ghi_nhan]);

CREATE INDEX [IX_SU_CO_id_phieu_thue] ON [SU_CO] ([id_phieu_thue]);

CREATE INDEX [IX_SU_CO_id_xe] ON [SU_CO] ([id_xe]);

CREATE UNIQUE INDEX [IX_TAI_KHOAN_email] ON [TAI_KHOAN] ([email]);

CREATE UNIQUE INDEX [IX_THANH_TOAN_NO_id_giao_dich] ON [THANH_TOAN_NO] ([id_giao_dich]);

CREATE INDEX [IX_THANH_TOAN_NO_id_khoan_no] ON [THANH_TOAN_NO] ([id_khoan_no]);

CREATE UNIQUE INDEX [IX_VI_DIEN_TU_id_tai_khoan] ON [VI_DIEN_TU] ([id_tai_khoan]);

CREATE INDEX [IX_XE_DAP_id_tram] ON [XE_DAP] ([id_tram]);

CREATE UNIQUE INDEX [IX_XE_DAP_ma_qr] ON [XE_DAP] ([ma_qr]);

CREATE INDEX [IX_YEU_CAU_HO_TRO_id_khach_hang] ON [YEU_CAU_HO_TRO] ([id_khach_hang]);

CREATE INDEX [IX_YEU_CAU_HO_TRO_id_nhan_vien_xu_ly] ON [YEU_CAU_HO_TRO] ([id_nhan_vien_xu_ly]);

CREATE INDEX [IX_YEU_CAU_HO_TRO_id_phieu_thue] ON [YEU_CAU_HO_TRO] ([id_phieu_thue]);

CREATE INDEX [IX_YEU_CAU_TRA_TAM_THOI_id_khach_hang] ON [YEU_CAU_TRA_TAM_THOI] ([id_khach_hang]);

CREATE INDEX [IX_YEU_CAU_TRA_TAM_THOI_id_nhan_vien_xac_nhan] ON [YEU_CAU_TRA_TAM_THOI] ([id_nhan_vien_xac_nhan]);

CREATE INDEX [IX_YEU_CAU_TRA_TAM_THOI_id_phieu_thue] ON [YEU_CAU_TRA_TAM_THOI] ([id_phieu_thue]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261121065241_InitialCreate', N'10.0.15');

COMMIT;
GO
