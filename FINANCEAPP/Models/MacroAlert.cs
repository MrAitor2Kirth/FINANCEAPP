using System.ComponentModel.DataAnnotations;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Aviso de política monetaria (SPEC-24-01, RF-8): un hecho factual detectado en los datos publicados (cambio de
    /// fase, movimiento fuerte, cambio de tipos, prima de riesgo o tendencia de M2). Un mismo hecho no se repite
    /// (índice único regla + indicador + fecha del dato). Nunca es una recomendación.
    /// </summary>
    public class MacroAlert : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        /// <summary>Identificador único del aviso</summary>
        [Key]
        public int Id { get; set; }

        /// <summary>Zona del catálogo: «us», «euro», «japan» o «spain»</summary>
        [Required]
        [StringLength(10)]
        public string Zone { get; set; } = string.Empty;

        /// <summary>Clave del indicador que dispara el aviso</summary>
        [Required]
        [StringLength(30)]
        public string IndicatorKey { get; set; } = string.Empty;

        /// <summary>Regla: literales de MacroRules («Fase», «Movimiento», «Tipos», «Prima», «M2»)</summary>
        [Required]
        [StringLength(20)]
        public string Rule { get; set; } = string.Empty;

        /// <summary>Fecha del dato que dispara el aviso</summary>
        public DateTime ObservationDate { get; set; }

        /// <summary>Texto factual del aviso, ya redactado</summary>
        [Required]
        [StringLength(300)]
        public string Message { get; set; } = string.Empty;

        /// <summary>Fecha en que se creó el aviso</summary>
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>Fecha en que se marcó como visto; vacío = no visto</summary>
        public DateTime? SeenAt { get; set; }
    }
}
