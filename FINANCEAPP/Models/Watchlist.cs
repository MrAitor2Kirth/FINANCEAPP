using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Lista de seguimiento con nombre (SPEC-01-13): agrupa símbolos de Yahoo que el usuario quiere vigilar,
    /// estén o no en cartera. Sus valores están en WatchlistItems, enlazados por <see cref="Id"/> sin clave foránea.
    /// </summary>
    public class Watchlist : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        /// <summary>Identificador único de la lista</summary>
        [Key]
        public int Id { get; set; }

        /// <summary>Nombre de la lista; único sin distinguir mayúsculas ni espacios (lo comprueba el servicio)</summary>
        [Required(ErrorMessage = "El nombre de la lista es obligatorio")]
        [StringLength(60, ErrorMessage = "El nombre no puede superar los 60 caracteres")]
        public string Name { get; set; } = string.Empty;

        /// <summary>Si la lista se muestra en Inicio</summary>
        public bool ShowOnHome { get; set; } = true;

        /// <summary>Orden de la lista en /watchlists y en Inicio</summary>
        public int SortOrder { get; set; }

        /// <summary>Fecha de creación</summary>
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>Fecha de la última modificación</summary>
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        /// <summary>Valores de la lista, en orden. Los rellena el servicio al leer; no se mapea a la base de datos.</summary>
        [NotMapped]
        public List<WatchlistItem> Items { get; set; } = new();
    }
}
