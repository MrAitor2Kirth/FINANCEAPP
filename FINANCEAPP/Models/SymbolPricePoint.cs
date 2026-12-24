using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Punto diario de cotización de un símbolo de las listas (SPEC-25-02), con las mismas reglas que los índices.
    /// Sin clave foránea: quitar el símbolo de todas las listas borra sus puntos.
    /// </summary>
    public class SymbolPricePoint : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        [Key]
        public int Id { get; set; }

        /// <summary>Símbolo (TrackedSymbol.Id)</summary>
        public int TrackedSymbolId { get; set; }

        public DateTime Date { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal Open { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal High { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal Low { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal Close { get; set; }

        public long Volume { get; set; }

        public DateTime FetchedAt { get; set; } = DateTime.Now;
    }
}
