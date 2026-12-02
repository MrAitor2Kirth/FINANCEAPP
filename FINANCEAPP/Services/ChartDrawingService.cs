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

        public async Task<ChartDrawingBatchResult> DeleteAllAsync(int companyId)
        {
            var all = await _context.ChartDrawings
                .Where(d => d.CompanyId == companyId)
                .ToListAsync();
            if (all.Count == 0)
            {
                return ChartDrawingBatchResult.Ok(new List<ChartDrawing>());
            }

            var copies = all.Select(d => d.Clone()).ToList();
            // Una sola tabla y un solo guardado: o se borran todos o ninguno, sin abrir transacción
            _context.ChartDrawings.RemoveRange(all);
            await _context.SaveChangesAsync();
            DetachAll(all);
            return ChartDrawingBatchResult.Ok(copies);
        }

        public async Task<ChartDrawingBatchResult> RestoreManyAsync(IReadOnlyList<ChartDrawing> snapshots)
        {
            if (snapshots.Count == 0)
            {
                return ChartDrawingBatchResult.Ok(new List<ChartDrawing>());
            }

            foreach (var snapshot in snapshots)
            {
                var error = ValidateInput(ToInput(snapshot));
                if (error != null)
                {
                    return ChartDrawingBatchResult.Fail(error);
                }
            }

            var ids = snapshots.Select(s => s.Id).ToList();
            if (await _context.ChartDrawings.AnyAsync(d => ids.Contains(d.Id)))
            {
                return ChartDrawingBatchResult.Fail("Alguno de los dibujos ya existe: no se ha restaurado ninguno.");
            }

            foreach (var group in snapshots.GroupBy(s => s.CompanyId))
            {
                var companyError = await ValidateCompanyAsync(group.Key);
                if (companyError != null)
                {
                    return ChartDrawingBatchResult.Fail(companyError);
                }

                var count = await _context.ChartDrawings.CountAsync(d => d.CompanyId == group.Key);
                if (count + group.Count() > ChartDrawingRules.MaxPerCompany)
                {
                    return ChartDrawingBatchResult.Fail($"Se superarían los {ChartDrawingRules.MaxPerCompany} dibujos de la empresa: no se ha restaurado ninguno.");
                }
            }

            var now = DateTime.Now;
            var restored = snapshots.Select(s =>
            {
                var copy = s.Clone();
                copy.UpdatedAt = now;
                return copy;
            }).ToList();

            _context.ChartDrawings.AddRange(restored);
            await _context.SaveChangesAsync();
            var result = restored.Select(d => d.Clone()).ToList();
            DetachAll(restored);
            return ChartDrawingBatchResult.Ok(result);
        }

        public async Task<ChartDrawingBatchResult> DeleteManyAsync(IReadOnlyList<int> drawingIds)
        {
            var ids = drawingIds.ToList();
            var found = await _context.ChartDrawings
                .Where(d => ids.Contains(d.Id))
                .ToListAsync();
            var copies = found.Select(d => d.Clone()).ToList();
            if (found.Count > 0)
            {
                _context.ChartDrawings.RemoveRange(found);
                await _context.SaveChangesAsync();
                DetachAll(found);
            }

            return ChartDrawingBatchResult.Ok(copies);
        }

        private void DetachAll(IEnumerable<ChartDrawing> drawings)
        {
            foreach (var drawing in drawings)
            {
                _context.Entry(drawing).State = EntityState.Detached;
            }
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
            drawing.ChannelOffset = normalized.ChannelOffset;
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
                case ChartDrawingRules.Range:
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

            // Rango (RF-26): distancia de la paralela; en la vertical son días enteros; el rectángulo no la usa
            if (input.ChannelOffset.HasValue && input.Kind != ChartDrawingRules.Range)
            {
                result.ChannelOffset = input.Kind == ChartDrawingRules.Vertical
                    ? Math.Round(input.ChannelOffset.Value, 0)
                    : Round(input.ChannelOffset);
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
            var isTrend = ChartDrawingRules.HasTwoPoints(input.Kind);
            var isRange = input.Kind == ChartDrawingRules.Range;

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

                if (isRange && (input.Date1!.Value.Date == input.Date2!.Value.Date || Round(input.Price1) == Round(input.Price2)))
                {
                    return "El rango necesita dos fechas y dos precios distintos";
                }

                if (input.Date1!.Value.Date == input.Date2!.Value.Date)
                {
                    return "La tendencia necesita dos fechas distintas";
                }
            }

            return ValidateChannel(input);
        }

        /// <summary>
        /// Rango con paralela (RF-26): la distancia no puede ser 0, la paralela no puede quedar con precio ≤ 0 y su fecha
        /// (vertical) tiene que ser válida.
        /// </summary>
        private static string? ValidateChannel(ChartDrawingInput input)
        {
            if (!input.ChannelOffset.HasValue || input.Kind == ChartDrawingRules.Range)
            {
                return null;
            }

            var offset = input.ChannelOffset.Value;
            if (input.Kind == ChartDrawingRules.Vertical)
            {
                var days = Math.Round(offset, 0);
                if (days == 0)
                {
                    return "El rango necesita una anchura mayor que 0";
                }

                // Más de ~137 años ya no es una fecha razonable (y AddDays fallaría)
                if (Math.Abs(days) > 50000 || (input.Date1.HasValue && !IsValidDate(input.Date1.Value.AddDays((double)days))))
                {
                    return "La fecha de la línea paralela no es válida";
                }

                return null;
            }

            if (Round(offset) == 0)
            {
                return "El rango necesita una anchura mayor que 0";
            }

            var prices = new[] { input.Price1, input.Kind == ChartDrawingRules.Trend ? input.Price2 : null };
            if (prices.Any(p => p.HasValue && p.Value + offset <= 0))
            {
                return "La línea paralela quedaría con un precio menor o igual que 0";
            }

            return null;
        }

        /// <summary>
        /// Calcula los datos de un dibujo pegado (RF-17): anclado al clic. La horizontal toma el precio del clic, la vertical
        /// su fecha y la tendencia pone su punto 1 en el clic y el punto 2 a la misma duración y con la misma diferencia de
        /// precio, para que conserve su forma.
        /// El rango se pega como la tendencia, con su esquina inicial en el clic. Si el punto 2 cae más allá del final del eje
        /// se pega igualmente y el modal alarga el eje (RF-24, 29/11/2026: antes se rechazaba); <paramref name="lastAxisDate"/>
        /// ya no limita el pegado. Devuelve null y el motivo en <paramref name="error"/> si los datos no son válidos.
        /// </summary>
        /// <param name="date2">Punto 2 ya calculado por el gráfico con las mismas sesiones (pegado en la misma temporalidad,
        /// forma exacta); vacío = la fecha del clic más la duración en días.</param>
        public static ChartDrawingInput? BuildPasted(ChartDrawingClip clip, DateTime date, decimal price, DateTime lastAxisDate, out string? error, DateTime? date2 = null)
        {
            error = null;
            var input = new ChartDrawingInput
            {
                Kind = clip.Kind,
                Color = clip.Color,
                Width = clip.Width,
                ExtendRight = ChartDrawingRules.HasTwoPoints(clip.Kind) && clip.ExtendRight,
                ChannelOffset = clip.ChannelOffset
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
                case ChartDrawingRules.Range:
                    var end = date2?.Date ?? date.Date.AddDays(clip.DurationDays);
                    var price2 = price + clip.PriceDelta;
                    if (price2 <= 0)
                    {
                        error = "El dibujo pegado daría un precio menor o igual que 0: pégalo a un precio más alto";
                        return null;
                    }

                    input.Date1 = date.Date;
                    input.Price1 = price;
                    input.Date2 = end;
                    input.Price2 = price2;
                    break;
                default:
                    error = "El tipo de dibujo no es válido";
                    return null;
            }

            error = ValidateInput(Normalize(input));
            return error == null ? Normalize(input) : null;
        }

        /// <summary>
        /// Altura de un rango (RF-25): del borde inferior al superior, en % sobre el precio inferior (2 decimales; null si
        /// el inferior no es mayor que 0) y en precio. Se calcula aquí y llega hecha al gráfico (principio 3).
        /// </summary>
        public static (decimal? Percent, decimal Difference) RangeHeight(decimal price1, decimal price2)
        {
            var low = Math.Min(price1, price2);
            var high = Math.Max(price1, price2);
            var difference = high - low;
            decimal? percent = low > 0 ? Math.Round(difference / low * 100m, 2) : null;
            return (percent, difference);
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
            ChannelOffset = drawing.ChannelOffset,
            Color = drawing.Color,
            Width = drawing.Width
        };

        private static decimal? Round(decimal? value) => value.HasValue ? Math.Round(value.Value, 4) : null;

        private static bool IsValidPrice(decimal? price) => price.HasValue && price.Value > 0 && price.Value <= MaxPrice;

        private static bool IsValidDate(DateTime? date) => date.HasValue && date.Value.Date >= MinDate && date.Value.Date <= MaxDate;
    }
}
