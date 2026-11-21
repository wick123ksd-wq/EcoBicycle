using System.Threading.Tasks;
using EcoBicycle.Models;

namespace EcoBicycle.Services
{
    public interface IDevelopmentTopUpService
    {
        Task<ViDienTu> SimulateTopUpAsync(string taiKhoanId, decimal amount);
    }
}
