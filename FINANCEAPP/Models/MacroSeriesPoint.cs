using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Observación publicada de un indicador de política monetaria (SPEC-24-01): balance de un banco central, tipo
    /// oficial, M2 o bono a 10 años. Una fila por indicador y fecha (índice único). La prima de riesgo no se guarda:
    /// se calcula al leer con los dos bonos.
    /// </summary>
    public class MacroSeriesPoint : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        /// <summary>Identificador único del punto</summary>
        [Key]
        public int Id { get; set; }

        /// <summary>Clave del indicador en el catálogo (p. ej. «us.balance»)</summary>
        [Required]
        [StringLength(30)]
        public string IndicatorKey { get; set; } = string.Empty;

        /// <summary>Fecha de la observación según la fuente</summary>
        public DateTime Date { get; set; }

        /// <summary>
        /// Valor en la unidad de la fuente. decimal(24,6): excepción documentada a decimal(18,2), porque los tipos y
        /// los bonos llevan decimales y los balances son números grandes.
        /// </summary>
        [Column(TypeName = "decimal(24,6)")]
        public decimal Value { get; set; }
    }
}
