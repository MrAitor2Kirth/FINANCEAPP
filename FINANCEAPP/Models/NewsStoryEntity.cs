using System.ComponentModel.DataAnnotations;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Entidad del catálogo de noticias asociada a una historia (SPEC-26-01, RF-6): la que la publica o la que aparece
    /// en ella. Única por historia; sin FK.
    /// </summary>
    public class NewsStoryEntity : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        /// <summary>Identificador único</summary>
        [Key]
        public int Id { get; set; }

        /// <summary>Historia</summary>
        public int StoryId { get; set; }

        /// <summary>Clave de la entidad en NewsSourceCatalog (p. ej. «goldman»)</summary>
        [Required]
        [StringLength(30)]
        public string EntityKey { get; set; } = string.Empty;
    }
}
