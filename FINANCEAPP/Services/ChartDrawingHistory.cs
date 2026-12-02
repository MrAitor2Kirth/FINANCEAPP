using FINANCEAPP.Models;

namespace FINANCEAPP.Services
{
    /// <summary>
    /// Historial de deshacer y rehacer de los dibujos de una empresa (SPEC-05-03, RF-20). Vive en memoria, sin base de
    /// datos: un máximo de 50 pasos; un cambio nuevo vacía los pasos por rehacer. Los dibujos se guardan como copias.
    /// </summary>
    public class ChartDrawingHistory
    {
        /// <summary>Pasos que se guardan como máximo</summary>
        public const int MaxSteps = 50;

        private readonly List<ChartDrawingChange> _undo = new();
        private readonly Stack<ChartDrawingChange> _redo = new();

        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;

        /// <summary>Número de pasos que se pueden deshacer</summary>
        public int UndoCount => _undo.Count;

        /// <summary>Registra un cambio ya guardado: vacía los pasos por rehacer y descarta el más antiguo si hay más de 50.</summary>
        public void Push(ChartDrawing? before, ChartDrawing? after)
        {
            if (before == null && after == null)
            {
                return;
            }

            _undo.Add(new ChartDrawingChange { Before = before?.Clone(), After = after?.Clone() });
            if (_undo.Count > MaxSteps)
            {
                _undo.RemoveAt(0);
            }

            _redo.Clear();
        }

        /// <summary>Registra el borrado de varios dibujos a la vez (papelera, RF-22) como un solo paso.</summary>
        public void PushDeletedGroup(IEnumerable<ChartDrawing> deleted)
        {
            var copies = deleted.Select(d => d.Clone()).ToList();
            if (copies.Count == 0)
            {
                return;
            }

            _undo.Add(new ChartDrawingChange { DeletedGroup = copies });
            if (_undo.Count > MaxSteps)
            {
                _undo.RemoveAt(0);
            }

            _redo.Clear();
        }

        /// <summary>
        /// Saca el último paso por deshacer sin pasarlo a rehacer: el que llama lo aplica y, si se guarda, llama a
        /// <see cref="CommitUndo"/>; si no se pudo guardar, llama a <see cref="CancelUndo"/> y el paso se conserva.
        /// </summary>
        public ChartDrawingChange? PeekUndo() => _undo.Count > 0 ? _undo[^1] : null;

        /// <summary>El paso deshecho con éxito pasa a rehacer.</summary>
        public void CommitUndo()
        {
            if (_undo.Count == 0)
            {
                return;
            }

            var change = _undo[^1];
            _undo.RemoveAt(_undo.Count - 1);
            _redo.Push(change);
        }

        /// <summary>Siguiente paso por rehacer sin sacarlo.</summary>
        public ChartDrawingChange? PeekRedo() => _redo.Count > 0 ? _redo.Peek() : null;

        /// <summary>El paso rehecho con éxito vuelve a deshacer (sin vaciar el resto por rehacer).</summary>
        public void CommitRedo()
        {
            if (_redo.Count == 0)
            {
                return;
            }

            _undo.Add(_redo.Pop());
        }

        /// <summary>Vacía todo el historial (al cerrar el gráfico o cambiar de empresa).</summary>
        public void Clear()
        {
            _undo.Clear();
            _redo.Clear();
        }
    }
}
