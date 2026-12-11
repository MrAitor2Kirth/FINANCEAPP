using System.ComponentModel.DataAnnotations;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Noticia de un medio (SPEC-26-01, RF-2): titular, resumen corto, enlace, medio y fecha. Nunca el texto del
    /// artículo. Pertenece a una historia (StoryId, sin FK). El enlace es único.
    /// </summary>
    public class NewsArticle : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        /// <summary>Identificador único de la noticia</summary>
        [Key]
        public int Id { get; set; }

        /// <summary>Historia a la que pertenece</summary>
        public int StoryId { get; set; }

        /// <summary>Clave del catálogo del medio que la publica (p. ej. «reuters»); vacío si no es del catálogo</summary>
        [StringLength(30)]
        public string? SourceKey { get; set; }

        /// <summary>Nombre del medio que la publica</summary>
        [Required]
        [StringLength(200)]
        public string Publisher { get; set; } = string.Empty;

        /// <summary>Titular, sin el nombre del medio al final</summary>
        [Required]
        [StringLength(500)]
        public string Title { get; set; } = string.Empty;

        /// <summary>Resumen corto del canal, sin HTML (máximo 500 caracteres)</summary>
        [StringLength(500)]
        public string? Summary { get; set; }

        /// <summary>Enlace de la noticia (único)</summary>
        [Required]
        [StringLength(2000)]
        public string Url { get; set; } = string.Empty;

        /// <summary>Fecha y hora de publicación, en hora del equipo</summary>
        public DateTime PublishedAt { get; set; }

        /// <summary>El canal no daba fecha (o era futura) y se usó la hora de descarga</summary>
        public bool DateEstimated { get; set; }

        /// <summary>Canal: literales de NewsRules («Fuente», «Empresa» o «Búsqueda»)</summary>
        [Required]
        [StringLength(20)]
        public string Channel { get; set; } = string.Empty;

        /// <summary>Fecha de descarga</summary>
        public DateTime FetchedAt { get; set; } = DateTime.Now;
    }
}
