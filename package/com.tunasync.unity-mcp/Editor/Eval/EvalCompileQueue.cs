// One snippet is compiled at a time, in the order they came in. Those that wait
// hold no thread. Up to 2.6.10 each of them blocked one of the thread pool, and
// the running compile needed that pool to read csc's output: with more snippets
// than processors it stood still until the pool had added enough threads, which
// it does about twice a second, and far less often on a busy PC.
using System;
using System.Threading;
using System.Threading.Tasks;

namespace TunaSync.UnityMCP.Editor
{
    internal sealed class EvalCompileQueue
    {
        private readonly SemaphoreSlim _turn = new SemaphoreSlim(1, 1);

        /// <summary>
        /// Runs work on a thread of its own once everything queued before it is
        /// done. A cancelled caller leaves the queue at once.
        /// </summary>
        public async Task<T> Run<T>(Func<T> work, CancellationToken ct)
        {
            await _turn.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                return await Task.Factory
                    .StartNew(work, ct, TaskCreationOptions.LongRunning, TaskScheduler.Default)
                    .ConfigureAwait(false);
            }
            finally
            {
                _turn.Release();
            }
        }
    }
}
