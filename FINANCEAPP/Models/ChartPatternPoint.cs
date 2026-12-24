using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Vela del tramo de un patrón (SPEC-25-02), copiada de su captura. Enlace por ChartPatternId, sin clave foránea.
    /// </summary>
    public class ChartPatternPoint : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        [Key]
        public int Id { get; set; }

        public int ChartPatternId { get; set; }

        /// <summary>Posición de la vela en el patrón (desde 0)</summary>
        public int Position { get; set; }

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

        /// <summary>Dinero negociado aproximado (traded_value de la captura)</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal TradedValue { get; set; }

        /// <summary>Tramo de volumen (RF-10 de SPEC-25-01), desde 1</summary>
        public int Segment { get; set; } = 1;
    }
}
