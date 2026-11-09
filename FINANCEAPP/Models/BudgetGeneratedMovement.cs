using System.ComponentModel.DataAnnotations;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Registro de cada periodo ya generado por una línea de presupuesto (SPEC-22-01, RF-9).
    /// Se conserva aunque se edite la línea, se borre el presupuesto o se borre el movimiento del banco.
    /// </summary>
    public class BudgetGeneratedMovement : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        [Key]
        public int Id { get; set; }

        /// <summary>Línea original de la serie (OriginLineId ?? Id de la línea)</summary>
        public int SeriesKey { get; set; }

        /// <summary>Inicio del periodo: día 1 del mes (Mensual), 1 de enero (Anual) o el lunes (Semanal)</summary>
        public DateTime PeriodStart { get; set; }

        /// <summary>Fecha de vencimiento con la que se creó el movimiento</summary>
        public DateTime DueDate { get; set; }

        /// <summary>Línea que lo generó (sin clave foránea)</summary>
        public int BudgetLineId { get; set; }

        /// <summary>Movimiento bancario creado (sin clave foránea; puede haberse borrado después)</summary>
        public int? BankOperationId { get; set; }

        public DateTime GeneratedAt { get; set; } = DateTime.Now;
    }
}
