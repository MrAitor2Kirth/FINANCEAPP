using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Cabecera de un presupuesto anual de ingresos y gastos personales (SPEC-22-01).
    /// Puede haber varios del mismo año, pero solo uno vigente por año.
    /// </summary>
    public class Budget : IImportTracked, ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "La descripción es obligatoria")]
        [StringLength(200, ErrorMessage = "La descripción no puede exceder 200 caracteres")]
        [Display(Name = "Descripción")]
        public string Description { get; set; } = string.Empty;

        [Range(2000, 2100, ErrorMessage = "El año debe estar entre 2000 y 2100")]
        [Display(Name = "Año")]
        public int Year { get; set; } = DateTime.Today.Year;

        /// <summary>Solo las líneas del presupuesto vigente de cada año generan movimientos</summary>
        [Display(Name = "Vigente")]
        public bool IsCurrent { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        /// <summary>Fecha y hora de la importación desde Excel (SPEC-22-02); vacía = alta manual. Campo interno.</summary>
        public DateTime? ImportedAt { get; set; }

        /// <summary>Líneas del presupuesto; las rellena BudgetService (sin clave foránea)</summary>
        [NotMapped]
        public List<BudgetLine> Lines { get; set; } = new();
    }
}
