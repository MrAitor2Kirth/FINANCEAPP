using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Patrón del gráfico (SPEC-25-02): copia en la base del tramo de una captura de SPEC-25-01 con sus ajustes de búsqueda
    /// y de simulación. La imagen se queda en la carpeta de la captura. Sin clave foránea.
    /// </summary>
    public class ChartPattern : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        [Key]
        public int Id { get; set; }

        /// <summary>Nombre único del patrón</summary>
        [Required(ErrorMessage = "El nombre es obligatorio")]
        [StringLength(80, ErrorMessage = "El nombre no puede superar los 80 caracteres")]
        public string Name { get; set; } = string.Empty;

        /// <summary>«Compra» o «Venta» (ChartPatternRules)</summary>
        [Required]
        [StringLength(10)]
        public string Direction { get; set; } = string.Empty;

        /// <summary>Temporalidad en la que se capturó y se busca: «daily» o «weekly»</summary>
        [Required]
        [StringLength(10)]
        public string Granularity { get; set; } = string.Empty;

        /// <summary>Empresa de la que sale el patrón (CompanyDetail.Id); null si ya no se sabe</summary>
        public int? SourceCompanyId { get; set; }

        /// <summary>Ticker del valor de origen</summary>
        [StringLength(20)]
        public string SourceSymbol { get; set; } = string.Empty;

        /// <summary>Nombre del valor de origen</summary>
        [StringLength(200)]
        public string SourceName { get; set; } = string.Empty;

        /// <summary>Carpeta de la captura (para la imagen); puede no existir ya</summary>
        [StringLength(1000)]
        public string? CaptureFolder { get; set; }

        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }

        /// <summary>Número de velas del patrón</summary>
        public int Candles { get; set; }

        /// <summary>Importe simulado de cada señal, en la divisa del valor</summary>
        [Column(TypeName = "decimal(18,2)")]
        [Range(0.01, 1000000000, ErrorMessage = "El importe debe ser mayor que 0")]
        public decimal Amount { get; set; }

        /// <summary>Comisión fija por operación (se cobra al entrar y al salir)</summary>
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, 1000000, ErrorMessage = "La comisión no puede ser negativa")]
        public decimal Commission { get; set; }

        /// <summary>Objetivo de ganancia en %</summary>
        [Column(TypeName = "decimal(18,2)")]
        [Range(0.01, 1000, ErrorMessage = "El objetivo debe ser mayor que 0")]
        public decimal TargetPct { get; set; }

        /// <summary>Pérdida máxima en % (positiva)</summary>
        [Column(TypeName = "decimal(18,2)")]
        [Range(0.01, 100, ErrorMessage = "La pérdida máxima debe estar entre 0 y 100")]
        public decimal StopPct { get; set; }

        /// <summary>Plazo máximo en velas</summary>
        [Range(1, 1000, ErrorMessage = "El plazo debe estar entre 1 y 1000 velas")]
        public int MaxCandles { get; set; }

        /// <summary>Factor del filtro de volumen relativo (el tramo debe estar entre patrón / factor y patrón × factor)</summary>
        [Column(TypeName = "decimal(18,2)")]
        [Range(1, 100, ErrorMessage = "El factor de volumen debe ser 1 o más")]
        public decimal VolumeFactor { get; set; }

        /// <summary>Factor del filtro de volatilidad</summary>
        [Column(TypeName = "decimal(18,2)")]
        [Range(1, 100, ErrorMessage = "El factor de volatilidad debe ser 1 o más")]
        public decimal VolatilityFactor { get; set; }

        /// <summary>Margen en puntos del % verde de cada tramo</summary>
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, 100, ErrorMessage = "El margen debe estar entre 0 y 100 puntos")]
        public decimal SegmentMarginPts { get; set; }

        /// <summary>Nota mínima (0–100) para dar señal; null = sin calibrar, no busca</summary>
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, 100, ErrorMessage = "El umbral debe estar entre 0 y 100")]
        public decimal? Threshold { get; set; }

        /// <summary>Pausado: no busca</summary>
        public bool IsPaused { get; set; }

        /// <summary>Volumen relativo del tramo del patrón (null sin 20 velas anteriores)</summary>
        [Column(TypeName = "decimal(18,6)")]
        public decimal? RelativeVolume { get; set; }

        /// <summary>Volatilidad de 20 periodos en la última vela del patrón (null sin datos)</summary>
        [Column(TypeName = "decimal(18,6)")]
        public decimal? Volatility20 { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        public DateTime? CalibratedAt { get; set; }
    }
}
