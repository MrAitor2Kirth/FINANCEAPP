using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Línea de detalle de un presupuesto (SPEC-22-01). Naturaleza, periodicidad, fecha de generación, estatus,
    /// tipo y categoría son literales definidos en BudgetRules.
    /// </summary>
    public class BudgetLine : IImportTracked, ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        [Key]
        public int Id { get; set; }

        /// <summary>Presupuesto al que pertenece (sin clave foránea)</summary>
        public int BudgetId { get; set; }

        /// <summary>«Ingreso» o «Gasto»</summary>
        [Required(ErrorMessage = "La naturaleza es obligatoria")]
        [StringLength(20)]
        [Display(Name = "Naturaleza")]
        public string Kind { get; set; } = "Gasto";

        [Required(ErrorMessage = "La descripción es obligatoria")]
        [StringLength(200, ErrorMessage = "La descripción no puede exceder 200 caracteres")]
        [Display(Name = "Descripción")]
        public string Description { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        [Range(0.01, 999999999.99, ErrorMessage = "El precio debe ser mayor que 0")]
        [Display(Name = "Precio")]
        public decimal Amount { get; set; }

        /// <summary>«Semanal», «Mensual» o «Anual»</summary>
        [Required(ErrorMessage = "La periodicidad es obligatoria")]
        [StringLength(20)]
        [Display(Name = "Periodicidad")]
        public string Periodicity { get; set; } = "Mensual";

        [Display(Name = "Generar movimientos bancarios")]
        public bool GenerateMovements { get; set; }

        /// <summary>«Principio de mes», «Final de mes» o «Fecha concreta»; nulo en Semanal</summary>
        [StringLength(20)]
        [Display(Name = "Fecha de generación")]
        public string? GenerationTiming { get; set; } = "Principio de mes";

        /// <summary>Día del mes (1–31), solo con Fecha concreta</summary>
        [Display(Name = "Día")]
        public int? Day { get; set; }

        /// <summary>Mes (1–12), solo en Anual</summary>
        [Display(Name = "Mes")]
        public int? Month { get; set; }

        /// <summary>No genera antes de esta fecha</summary>
        [Display(Name = "Desde")]
        public DateTime? DateFrom { get; set; }

        /// <summary>No genera después de esta fecha</summary>
        [Display(Name = "Hasta")]
        public DateTime? DateTo { get; set; }

        /// <summary>Cuenta de la línea (texto de consulta); vacía = la cuenta por defecto de Configuración</summary>
        [StringLength(200)]
        [Display(Name = "Cuenta bancaria")]
        public string? BankAccountName { get; set; }

        /// <summary>Cuenta de la línea (SPEC-19-01, sin clave foránea); vacía con nombre vacío = la cuenta por defecto</summary>
        public int? BankAccountId { get; set; }

        [Required(ErrorMessage = "El estatus es obligatorio")]
        [StringLength(20)]
        [Display(Name = "Estatus")]
        public string Status { get; set; } = "Básico";

        /// <summary>«Fijo» o «Variable»</summary>
        [Required(ErrorMessage = "El tipo es obligatorio")]
        [StringLength(20)]
        [Display(Name = "Tipo")]
        public string CostType { get; set; } = "Fijo";

        [Required(ErrorMessage = "La categoría es obligatoria")]
        [StringLength(20)]
        [Display(Name = "Categoría")]
        public string Category { get; set; } = "Otros";

        [StringLength(500, ErrorMessage = "Las notas no pueden exceder 500 caracteres")]
        [Display(Name = "Notas")]
        public string? Notes { get; set; }

        /// <summary>
        /// Línea original de la que se copió (sin clave foránea). Una copia comparte con su original
        /// el registro de movimientos generados (RF-9).
        /// </summary>
        public int? OriginLineId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>Fecha y hora de la importación desde Excel (SPEC-22-02); vacía = alta manual. Campo interno.</summary>
        public DateTime? ImportedAt { get; set; }

        /// <summary>Clave del registro de movimientos generados: la línea original o, si no es copia, ella misma</summary>
        [NotMapped]
        public int SeriesKey => OriginLineId ?? Id;
    }
}
