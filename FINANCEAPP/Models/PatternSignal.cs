using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Señal de un patrón en un valor (SPEC-25-02) con su simulación. Guarda copia de los ajustes del patrón en el momento de
    /// la señal. No es una operación: no toca la cartera ni el patrimonio. Sin claves foráneas.
    /// </summary>
    public class PatternSignal : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        [Key]
        public int Id { get; set; }

        /// <summary>Patrón (ChartPattern.Id); se conserva aunque el patrón se borre</summary>
        public int ChartPatternId { get; set; }

        [StringLength(80)]
        public string PatternName { get; set; } = string.Empty;

        /// <summary>Empresa (CompanyDetail.Id) o null si es un valor de las listas</summary>
        public int? CompanyId { get; set; }

        /// <summary>Símbolo de las listas (TrackedSymbol.Id) o null si es una empresa</summary>
        public int? TrackedSymbolId { get; set; }

        [StringLength(20)]
        public string Symbol { get; set; } = string.Empty;

        [StringLength(200)]
        public string DisplayName { get; set; } = string.Empty;

        [StringLength(3)]
        public string Currency { get; set; } = string.Empty;

        [StringLength(10)]
        public string Granularity { get; set; } = string.Empty;

        /// <summary>«Compra» o «Venta»</summary>
        [StringLength(10)]
        public string Direction { get; set; } = string.Empty;

        /// <summary>Fecha de la vela que da la señal</summary>
        public DateTime SignalDate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Score { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal EntryPrice { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        [Range(0.01, 1000000000, ErrorMessage = "El importe debe ser mayor que 0")]
        public decimal Amount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        [Range(0, 1000000, ErrorMessage = "La comisión no puede ser negativa")]
        public decimal Commission { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TargetPct { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal StopPct { get; set; }

        public int MaxCandles { get; set; }

        /// <summary>«Abierta» o «Cerrada»</summary>
        [StringLength(10)]
        public string Status { get; set; } = string.Empty;

        /// <summary>Motivo de cierre (ChartPatternRules); null mientras está abierta</summary>
        [StringLength(20)]
        public string? CloseReason { get; set; }

        /// <summary>Última vela cerrada aplicada a la simulación</summary>
        public DateTime LastDate { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal LastClose { get; set; }

        public int CandlesElapsed { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal ResultPct { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal ResultAmount { get; set; }

        public DateTime? ClosedAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
