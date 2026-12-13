using Core.Librarys.SQLite;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Core.Servicers.Instances
{
    public class Database : IDatabase
    {
        private readonly SemaphoreSlim _writeSemaphore = new SemaphoreSlim(1, 1);
        private Action _currentWriteRelease;
        private readonly TimeSpan _writeTimeout = TimeSpan.FromSeconds(30);

        public TaiDbContext GetReaderContext()
        {
            var ctx = new TaiDbContext();
            ctx.Configuration.AutoDetectChangesEnabled = false;
            return ctx;
        }

        public void CloseReader()
        {
        }

        public TaiDbContext GetWriterContext()
        {
            if (!_writeSemaphore.Wait(_writeTimeout))
            {
                throw new TimeoutException("Acquire database writer lock timed out.");
            }

            int released = 0;
            Action release = () =>
            {
                if (Interlocked.Exchange(ref released, 1) == 0)
                {
                    _writeSemaphore.Release();
                }
            };
            _currentWriteRelease = release;

            try
            {
                return new TaiDbContext(release);
            }
            catch
            {
                Interlocked.Exchange(ref _currentWriteRelease, null)?.Invoke();
                throw;
            }
        }

        public void CloseWriter()
        {
            Interlocked.Exchange(ref _currentWriteRelease, null)?.Invoke();
        }
    }
}
