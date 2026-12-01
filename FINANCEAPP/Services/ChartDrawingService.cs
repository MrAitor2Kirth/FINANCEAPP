using Microsoft.EntityFrameworkCore;
using FINANCEAPP.Data;
using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Implementación de <see cref="IChartDrawingService"/> sobre la tabla ChartDrawings (SPEC-05-03, RF-19).
    /// Cada llamada toca una sola tabla y guarda una vez: no abre transacción.
    /// </summary>
    public class ChartDrawingService : IChartDrawingService
    {
        private static readonly DateTime MinDate = new(1970, 1, 1);
        private static readonly DateTime MaxDate = new(2100, 12, 31);
        private const decimal MaxPrice = 1_000_000_000m;

        private readonly AppDbContext _context;

        public ChartDrawingService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<ChartDrawing>> GetForCompanyAsync(int companyId)
        {
            return await _context.ChartDrawings
                .AsNoTracking()
                .Where(d => d.CompanyId == companyId)
                .OrderBy(d => d.Id)
                .ToListAsync();
        }

        public async Task<ChartDrawingResult> CreateAsync(int companyId, ChartDrawingInput input)
        {
            var error = ValidateInput(input);
            if (error != null)
            {
                return ChartDrawingResult.Fail(error);
            }

            error = await ValidateCompanyAsync(companyId);
            if (error != null)
            {
                return ChartDrawingResult.Fail(error);
            }

            var now = DateTime.Now;
            var drawing = new ChartDrawing
            {
                CompanyId = companyId,
                CreatedAt = now,
                UpdatedAt = now
            };
            Apply(drawing, input);

            return await SaveNewAsync(drawing);
        }

        public async Task<ChartDrawingResult> UpdateAsync(int drawingId, ChartDrawingInput input)
        {
            var drawing = await _context.ChartDrawings.FindAsync(drawingId);
            if (drawing == null)
            {
                return ChartDrawingResult.Fail("El dibujo ya no existe.");
            }

            // El tipo no cambia: un dibujo no se convierte en otro
            input.Kind = drawing.Kind;
            var error = ValidateInput(input);
            if (error != null)
            {
                _context.Entry(drawing).State = EntityState.Detached;
                return ChartDrawingResult.Fail(error);
            }

            Apply(drawing, input);
            drawing.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            var saved = drawing.Clone();
            _context.Entry(drawing).State = EntityState.Detached;
            return ChartDrawingResult.Ok(saved);
        }

        public async Task<ChartDrawingResult> DeleteAsync(int drawingId)
        {
            var drawing = await _context.ChartDrawings.FindAsync(drawingId);
            if (drawing == null)
            {
                return ChartDrawingResult.Fail("El dibujo ya no existe.");
            }

            _context.ChartDrawings.Remove(drawing);
            await _context.SaveChangesAsync();
            _context.Entry(drawing).State = EntityState.Detached;
            return ChartDrawingResult.Ok();
        }

        public async Task<ChartDrawingResult> RestoreAsync(ChartDrawing snapshot)
        {
            var error = ValidateInput(ToInput(snapshot));
            if (error != null)
            {
                return ChartDrawingResult.Fail(error);
            }

            error = await ValidateCompanyAsync(snapshot.CompanyId);
            if (error != null)
            {
                return ChartDrawingResult.Fail(error);
            }

            if (await _context.ChartDrawings.AnyAsync(d => d.Id == snapshot.Id))
            {
                return ChartDrawingResult.Fail("El dibujo ya existe.");
            }

            var drawing = snapshot.Clone();
            drawing.UpdatedAt = DateTime.Now;
            return await SaveNewAsync(drawing);
        }

        public async Task<ChartDrawingResult> ApplyAsync(ChartDrawing? from, ChartDrawing? to)
        {
            if (from == null && to == null)
            {
                return ChartDrawingResult.Ok();
            }

            if (from == null)
            {
                return await RestoreAsync(to!);
            }

            if (to == null)
            {
                return await DeleteAsync(from.Id);
            }

            return await UpdateAsync(from.Id, ToInput(to));
        }

        private async Task<ChartDrawingResult> SaveNewAsync(ChartDrawing drawing)
        {
            // Máximo por empresa (RF-19)
            var count = await _context.ChartDrawings.CountAsync(d => d.CompanyId == drawing.CompanyId);
            if (count >= ChartDrawingRules.MaxPerCompany)
            {
                return ChartDrawingResult.Fail($"Una empresa no puede tener más de {ChartDrawingRules.MaxPerCompany} dibujos");
            }

            _context.ChartDrawings.Add(drawing);
            await _context.SaveChangesAsync();
            var saved = drawing.Clone();
            _context.Entry(drawing).State = EntityState.Detached;
            return ChartDrawingResult.Ok(saved);
        }

        private async Task<string?> ValidateCompanyAsync(int companyId)
        {
            return await _context.CompanyDetails.AnyAsync(c => c.Id == companyId) ? null : "La empresa ya no existe.";
        }

        /// <summary>Copia en el dibujo los datos ya validados y normalizados de la entrada</summary>
        private static void Apply(ChartDrawing drawing, ChartDrawingInput input)
        {
            var normalized = Normalize(input);
            drawing.Kind = normalized.Kind;
            drawing.Date1 = normalized.Date1;
            drawing.Price1 = normalized.Price1;
            drawing.Date2 = normalized.Date2;
            drawing.Price2 = normalized.Price2;
            drawing.ExtendRight = normalized.ExtendRight;
            drawing.Color = normalized.Color.ToUpperInvariant();
            drawing.Width = normalized.Width;
        }

        /// <summary>
        /// Deja cada tipo solo con los datos que usa (la horizontal sin fecha, la vertical sin precio, la prolongación solo
        /// en la tendencia) y la tendencia con su punto de fecha más antigua primero. Fechas sin hora, precios a 4 decimales.
        /// </summary>
        public static ChartDrawingInput Normalize(ChartDrawingInput input)
        {
            var result = new ChartDrawingInput
            {
                Kind = input.Kind,
                Color = input.Color,
                Width = input.Width
            };

            switch (input.Kind)
            {
                case ChartDrawingRules.Horizontal:
                    result.Price1 = Round(input.Price1);
                    break;
                case ChartDrawingRules.Vertical:
                    result.Date1 = input.Date1?.Date;
                    break;
                case ChartDrawingRules.Trend:
                    var date1 = input.Date1?.Date;
                    var date2 = input.Date2?.Date;
                    var price1 = Round(input.Price1);
                    var price2 = Round(input.Price2);
                    if (date1 > date2)
                    {
                        (date1, date2) = (date2, date1);
                        (price1, price2) = (price2, price1);
                    }

                    result.Date1 = date1;
                    result.Price1 = price1;
                    result.Date2 = date2;
                    result.Price2 = price2;
                    result.ExtendRight = input.ExtendRight;
                    break;
            }

            return result;
        }

        /// <summary>
        /// Reglas de RF-15 y RF-19 sobre los datos del dibujo, sin consultar la BD: tipo, anclas de cada tipo, precio mayor
        /// que 0, fechas razonables, tendencia con dos fechas distintas, color de la paleta y grosor de 1 a 3.
        /// </summary>
        public static string? ValidateInput(ChartDrawingInput input)
        {
            if (!ChartDrawingRules.IsKind(input.Kind))
            {
                return "El tipo de dibujo no es válido";
            }

            if (!ChartDrawingRules.IsPaletteColor(input.Color))
            {
                return "El color no es válido";
            }

            if (input.Width < ChartDrawingRules.MinWidth || input.Width > ChartDrawingRules.MaxWidth)
            {
                return $"El grosor debe estar entre {ChartDrawingRules.MinWidth} y {ChartDrawingRules.MaxWidth}";
            }

            var needsPrice1 = input.Kind != ChartDrawingRules.Vertical;
            var needsDate1 = input.Kind != ChartDrawingRules.Horizontal;
            var isTrend = input.Kind == ChartDrawingRules.Trend;

            if (needsPrice1 && !IsValidPrice(input.Price1))
            {
                return "El precio debe ser mayor que 0";
            }

            if (needsDate1 && !IsValidDate(input.Date1))
            {
                return "La fecha no es válida";
            }

            if (isTrend)
            {
                if (!IsValidPrice(input.Price2))
                {
                    return "El precio debe ser mayor que 0";
                }

                if (!IsValidDate(input.Date2))
                {
                    return "La fecha no es válida";
                }

                if (input.Date1!.Value.Date == input.Date2!.Value.Date)
                {
                    return "La tendencia necesita dos fechas distintas";
                }
            }

            return null;
        }

        /// <summary>
        /// Calcula los datos de un dibujo pegado (RF-17): anclado al clic. La horizontal toma el precio del clic, la vertical
        /// su fecha y la tendencia pone su punto 1 en el clic y el punto 2 a la misma duración y con la misma variación.
        /// Devuelve null y el motivo en <paramref name="error"/> si no cabe: la tendencia no puede acabar más allá del
        /// final del eje (<paramref name="lastAxisDate"/>).
        /// </summary>
        public static ChartDrawingInput? BuildPasted(ChartDrawingClip clip, DateTime date, decimal price, DateTime lastAxisDate, out string? error)
        {
            error = null;
            var input = new ChartDrawingInput
            {
                Kind = clip.Kind,
                Color = clip.Color,
                Width = clip.Width,
                ExtendRight = clip.Kind == ChartDrawingRules.Trend && clip.ExtendRight
            };

            switch (clip.Kind)
            {
                case ChartDrawingRules.Horizontal:
                    input.Price1 = price;
                    break;
                case ChartDrawingRules.Vertical:
                    input.Date1 = date.Date;
                    break;
                case ChartDrawingRules.Trend:
                    var date2 = date.Date.AddDays(clip.DurationDays);
                    if (date2 > lastAxisDate.Date)
                    {
                        error = "La tendencia pegada se sale del eje: pégala más a la izquierda";
                        return null;
                    }

                    var price2 = price * (1 + clip.Variation);
                    if (price2 <= 0)
                    {
                        error = "La tendencia pegada daría un precio menor o igual que 0: pégala a un precio más alto";
                        return null;
                    }

                    input.Date1 = date.Date;
                    input.Price1 = price;
                    input.Date2 = date2;
                    input.Price2 = price2;
                    break;
                default:
                    error = "El tipo de dibujo no es válido";
                    return null;
            }

            error = ValidateInput(Normalize(input));
            return error == null ? Normalize(input) : null;
        }

        /// <summary>Datos de un dibujo guardado como entrada (para actualizarlo o restaurarlo)</summary>
        public static ChartDrawingInput ToInput(ChartDrawing drawing) => new()
        {
            Kind = drawing.Kind,
            Date1 = drawing.Date1,
            Price1 = drawing.Price1,
            Date2 = drawing.Date2,
            Price2 = drawing.Price2,
            ExtendRight = drawing.ExtendRight,
            Color = drawing.Color,
            Width = drawing.Width
        };

        private static decimal? Round(decimal? value) => value.HasValue ? Math.Round(value.Value, 4) : null;

        private static bool IsValidPrice(decimal? price) => price.HasValue && price.Value > 0 && price.Value <= MaxPrice;

        private static bool IsValidDate(DateTime? date) => date.HasValue && date.Value.Date >= MinDate && date.Value.Date <= MaxDate;
    }
}
