using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Línea dibujada por el usuario sobre el gráfico de cotización de una empresa (SPEC-05-03, RF-14 a RF-20).
    /// Se guarda en fecha y precio, nunca en píxeles: horizontal (solo precio), vertical (solo fecha) o tendencia (dos puntos).
    /// </summary>
    public class ChartDrawing : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        /// <summary>Identificador único del dibujo</summary>
        [Key]
        public int Id { get; set; }

        /// <summary>Empresa del dibujo (CompanyDetail.Id). Sin clave foránea: CompanyService lo borra con la empresa.</summary>
        [Required(ErrorMessage = "La empresa es obligatoria")]
        public int CompanyId { get; set; }

        /// <summary>Tipo: "Horizontal", "Vertical" o "Trend" (ChartDrawingRules)</summary>
        [Required(ErrorMessage = "El tipo de dibujo es obligatorio")]
        [StringLength(20, ErrorMessage = "El tipo de dibujo no puede superar los 20 caracteres")]
        public string Kind { get; set; } = string.Empty;

        /// <summary>Fecha del primer punto (vertical y tendencia; la horizontal no lleva fecha)</summary>
        public DateTime? Date1 { get; set; }

        /// <summary>Precio del primer punto (horizontal y tendencia; la vertical no lleva precio)</summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal? Price1 { get; set; }

        /// <summary>Fecha del segundo punto (solo la tendencia)</summary>
        public DateTime? Date2 { get; set; }

        /// <summary>Precio del segundo punto (solo la tendencia)</summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal? Price2 { get; set; }

        /// <summary>
        /// Rango (RF-26): distancia de la línea paralela. Horizontal y tendencia: en precio, con signo (positiva = por
        /// encima); vertical: en días, con signo (positiva = a la derecha). Vacía = línea sola.
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal? ChannelOffset { get; set; }

        /// <summary>Si la tendencia se prolonga a la derecha hasta el final del eje</summary>
        public bool ExtendRight { get; set; }

        /// <summary>Color #RRGGBB de la paleta de ChartDrawingRules</summary>
        [Required(ErrorMessage = "El color es obligatorio")]
        [StringLength(7, ErrorMessage = "El color no es válido")]
        public string Color { get; set; } = string.Empty;

        /// <summary>Grosor en píxeles (1 a 3)</summary>
        [Range(1, 3, ErrorMessage = "El grosor debe estar entre 1 y 3")]
        public int Width { get; set; } = 2;

        /// <summary>Fecha de creación</summary>
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>Fecha de la última modificación</summary>
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        /// <summary>Copia independiente del dibujo (historial de deshacer y resultados sin seguimiento)</summary>
        public ChartDrawing Clone() => (ChartDrawing)MemberwiseClone();
    }
}
