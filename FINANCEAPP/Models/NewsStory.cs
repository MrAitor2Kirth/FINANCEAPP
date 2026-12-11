using System.ComponentModel.DataAnnotations;

namespace FINANCEAPP.Models
{
    /// <summary>
    /// Historia de noticias (SPEC-26-01, RF-4): las noticias de distintos medios que cuentan lo mismo, agrupadas en una.
    /// La parte de la relevancia que depende de las empresas del usuario no se guarda: se calcula al leer (NewsRules).
    /// </summary>
    public class NewsStory : ISystemIdentified
    {
        /// <summary>Identificador global e inmutable del registro (SPEC-19-01). Campo interno.</summary>
        public Guid SystemId { get; set; }

        /// <summary>Identificador único de la historia</summary>
        [Key]
        public int Id { get; set; }

        /// <summary>Día de la historia: fecha (hora del equipo) de su primera noticia</summary>
        public DateTime StoryDate { get; set; }

        /// <summary>Fecha y hora de la primera noticia</summary>
        public DateTime FirstPublishedAt { get; set; }

        /// <summary>Fecha y hora de la última noticia</summary>
        public DateTime LastPublishedAt { get; set; }

        /// <summary>Titular de la noticia del medio de más peso</summary>
        [Required]
        [StringLength(500)]
        public string Title { get; set; } = string.Empty;

        /// <summary>Palabras significativas del titular, separadas por espacios, para agrupar sin recalcular</summary>
        [Required]
        [StringLength(500)]
        public string NormalizedTitle { get; set; } = string.Empty;

        /// <summary>Suma de los pesos de los medios y entidades distintos de la historia</summary>
        public decimal SourceWeight { get; set; }

        /// <summary>Algún titular contiene palabras clave de mercado (resultados, OPA, tipos…)</summary>
        public bool HasKeywords { get; set; }

        /// <summary>Puntuación de la IA de 0 a 10 (RF-9); vacío = sin puntuar</summary>
        public int? AiScore { get; set; }

        /// <summary>Resumen de una línea de la IA</summary>
        [StringLength(300)]
        public string? AiSummary { get; set; }

        /// <summary>Fecha en que la puntuó la IA</summary>
        public DateTime? AiScoredAt { get; set; }

        /// <summary>Recibió otra noticia después de puntuarla la IA</summary>
        public bool AiStale { get; set; }

        /// <summary>Fecha de creación</summary>
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>Fecha de la última modificación</summary>
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}
