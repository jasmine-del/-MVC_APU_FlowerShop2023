using System.ComponentModel.DataAnnotations;

namespace MVC_APU_FlowerShop2023.Models
{
    public class reservationInfo
    {
        [Required]
        public string? customer { get; set; }

        [Range(1, 10)]
        public int pax { get; set; }

        public DateTime ReservedDate { get; set; } = DateTime.Now;

        [DataType(DataType.Date)]
        public DateTime ReservationDate { get; set; }
    }
}
