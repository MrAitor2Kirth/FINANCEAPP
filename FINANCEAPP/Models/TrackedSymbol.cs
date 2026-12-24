using System.ComponentModel.DataAnnotations;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Símbolo de las listas de seguimiento con histórico guardado (SPEC-25-02, cambio de SPEC-01-13). Uno por símbolo
    /// aunque esté en varias listas; su histórico diario va en SymbolPricePoints.
    /// </summary>
    public class TrackedSymbol : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        [Key]
        public int Id { get; set; }

        /// <summary>Símbolo de Yahoo en mayúsculas; único</summary>
        [Required]
        [StringLength(20)]
        public string Symbol { get; set; } = string.Empty;

        [StringLength(200)]
        public string Name { get; set; } = string.Empty;

        [StringLength(3)]
        public string Currency { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
