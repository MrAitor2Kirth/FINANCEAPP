using System.ComponentModel.DataAnnotations;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Empresa asociada a una historia (SPEC-26-01, RF-6): una empresa de /companies (CompanyId, enlace por Id sin FK) o
    /// un valor de las listas de seguimiento que no es una empresa (Symbol). Única por historia.
    /// </summary>
    public class NewsStoryCompany : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        /// <summary>Identificador único</summary>
        [Key]
        public int Id { get; set; }

        /// <summary>Historia</summary>
        public int StoryId { get; set; }

        /// <summary>Empresa de /companies; vacío si es un valor de seguimiento</summary>
        public int? CompanyId { get; set; }

        /// <summary>Símbolo de un valor de seguimiento que no es una empresa; vacío si es una empresa</summary>
        [StringLength(30)]
        public string? Symbol { get; set; }
    }
}
