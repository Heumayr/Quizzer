using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.Logic.Context;
using System.Collections.Concurrent;

namespace Quizzer.Logic.Controller
{
    public abstract class GenericController<TEntity> : ControllerBase
        where TEntity : ModelBase, ICloneWithoutReferences<TEntity>, new()
    {
        private readonly ConcurrentDictionary<Guid, TEntity> _PendingWriteBack = new();

        private DbSet<TEntity>? entitySet;

        protected GenericController()
        {
        }

        protected GenericController(ControllerBase other) : base(other)
        {
        }

        internal DataContext CurrentContext => Context ??= new DataContext();

        public DbSet<TEntity> EntitySet => entitySet ??= CurrentContext.GetDbSet<TEntity>();

        protected virtual Task<TEntity> BeforeActionAsync(TEntity entity, Actions action)
        {
            return Task.FromResult(entity);
        }

        protected virtual Task<TEntity> AfterActionAsync(TEntity entity, Actions action)
        {
            return Task.FromResult(entity);
        }

        protected virtual IQueryable<TEntity> SetQueryAttributes(IQueryable<TEntity> query, Actions action)
        {
            return query;
        }

        /// <summary>
        /// Leseabfrage ohne Nachverfolgung, aber <b>mit Identitaetsaufloesung</b>.
        /// <para>
        /// Ein blosses <c>AsNoTracking()</c> erzeugt je Ergebniszeile eine eigene Instanz. Steht
        /// derselbe Datensatz zweimal im Graphen - ein Spieler als Moderator <i>und</i> als
        /// Mitspieler -, kommen zwei Objekte mit derselben Id zurueck. Wird eines davon spaeter
        /// wieder angehaengt, wirft EF <i>"another instance with the same key value is already
        /// being tracked"</i>.
        /// </para>
        /// <para>
        /// Gemessen 2026-09-06: genau das riss beim Oeffnen eines Spiels ab, sobald der
        /// Rasteraufbau eine fehlende Zelle nachlegen musste und der Moderator zugleich
        /// mitspielte. Die Aufloesung liefert je Schluessel eine Instanz und kostet hier nichts -
        /// es geht um ein Spielfeld, nicht um einen Massenbericht.
        /// </para>
        /// </summary>
        protected virtual IQueryable<TEntity> CreateReadQuery(Actions action)
        {
            return SetQueryAttributes(EntitySet.AsNoTrackingWithIdentityResolution().AsQueryable(), action);
        }

        protected virtual IQueryable<TEntity> CreateWriteQuery(Actions action)
        {
            return SetQueryAttributes(EntitySet.AsQueryable(), action);
        }

        protected virtual TEntity CloneForEf(TEntity entity, bool copyIdentity = true, bool clearRowVersion = false)
        {
            var clone = entity.CloneWithoutReferences(copyIdentity);

            if (clearRowVersion)
                clone.RowVersion = null;

            return clone;
        }

        protected virtual void ApplyConcurrencyOriginalValue(TEntity source, TEntity target)
        {
            var property = CurrentContext.Entry(target).Property<byte[]?>(nameof(ModelBase.RowVersion));
            property.IsModified = false;

            if (source.RowVersion == null)
                return;

            property.OriginalValue = source.RowVersion.ToArray();
        }

        protected virtual void RegisterWriteBack(TEntity original, TEntity tracked)
        {
            if (tracked.Id == Guid.Empty)
                return;

            _PendingWriteBack[tracked.Id] = original;
        }

        protected virtual void WriteBackGeneratedValues()
        {
            foreach (var entry in CurrentContext.ChangeTracker.Entries<TEntity>())
            {
                if (entry.Entity.Id == Guid.Empty)
                    continue;

                if (_PendingWriteBack.TryGetValue(entry.Entity.Id, out var original))
                {
                    original.Id = entry.Entity.Id;
                    original.RowVersion = entry.Entity.RowVersion?.ToArray();
                }
            }

            _PendingWriteBack.Clear();
        }

        protected virtual async Task<TEntity?> FindForWriteAsync(
            Guid id,
            Actions action,
            Func<IQueryable<TEntity>, IQueryable<TEntity>>? include = null)
        {
            var local = EntitySet.Local.FirstOrDefault(e => e.Id == id);
            if (local != null)
                return local;

            IQueryable<TEntity> query = CreateWriteQuery(action);

            if (include != null)
                query = include(query);

            return await query.FirstOrDefaultAsync(e => e.Id == id).ConfigureAwait(false);
        }

        /// <summary>
        /// Wie <see cref="FindForWriteAsync"/>, aber alle genannten Datensätze mit <b>einer</b> Abfrage (AP12). Was
        /// schon verfolgt ist, wird nicht noch einmal gelesen; was es nicht gibt, fehlt im Ergebnis.
        /// </summary>
        /// <param name="ids">Die gesuchten Kennungen; leere und doppelte sind erlaubt.</param>
        /// <param name="action">Bestimmt die Include-Kette, siehe <see cref="SetQueryAttributes"/>.</param>
        /// <returns>Die verfolgten Datensätze nach Kennung.</returns>
        internal async Task<Dictionary<Guid, TEntity>> LoadForWriteAsync(IEnumerable<Guid> ids, Actions action)
        {
            var wanted = ids.Where(id => id != Guid.Empty).ToHashSet();
            var found = EntitySet.Local.Where(e => wanted.Contains(e.Id)).ToDictionary(e => e.Id);
            var missing = wanted.Where(id => !found.ContainsKey(id)).ToList();

            if (missing.Count == 0)
                return found;

            var loaded = await CreateWriteQuery(action)
                .Where(e => missing.Contains(e.Id))
                .ToListAsync()
                .ConfigureAwait(false);

            foreach (var entity in loaded)
                found[entity.Id] = entity;

            return found;
        }

        public virtual async ValueTask<EntityEntry<TEntity>> InsertAsync(TEntity entity)
        {
            ArgumentNullException.ThrowIfNull(entity);

            var working = await BeforeActionAsync(entity, Actions.Insert).ConfigureAwait(false);

            if (working.Id == Guid.Empty)
                working.Id = Guid.NewGuid();

            var prepared = CloneForEf(working, copyIdentity: true, clearRowVersion: true);

            var entry = await EntitySet.AddAsync(prepared).ConfigureAwait(false);

            RegisterWriteBack(entity, entry.Entity);

            await AfterActionAsync(entry.Entity, Actions.Insert).ConfigureAwait(false);

            return entry;
        }

        public virtual async ValueTask<TEntity?> GetAsync(Guid? id)
        {
            if (!id.HasValue || id.Value == Guid.Empty)
                return null;

            var entity = await CreateReadQuery(Actions.Get)
                .FirstOrDefaultAsync(e => e.Id == id.Value)
                .ConfigureAwait(false);

            if (entity == null)
                return null;

            return await AfterActionAsync(entity, Actions.Get).ConfigureAwait(false);
        }

        /// <summary>
        /// Wie <see cref="GetAsync(Guid?)"/> samt derselben Include-Kette, aber alle genannten Datensätze mit einer Abfrage (AP12).
        /// </summary>
        /// <returns>Die Datensätze nach Kennung; was es nicht gibt, fehlt.</returns>
        public async Task<Dictionary<Guid, TEntity>> GetManyAsync(IEnumerable<Guid> ids)
        {
            var wanted = ids.Where(id => id != Guid.Empty).Distinct().ToList();

            if (wanted.Count == 0)
                return [];

            var entities = await CreateReadQuery(Actions.Get)
                .Where(e => wanted.Contains(e.Id))
                .ToListAsync()
                .ConfigureAwait(false);

            var result = new Dictionary<Guid, TEntity>(entities.Count);

            foreach (var entity in entities)
                result[entity.Id] = await AfterActionAsync(entity, Actions.Get).ConfigureAwait(false);

            return result;
        }

        public virtual async Task<TEntity[]> GetAllAsync()
        {
            var entities = await CreateReadQuery(Actions.GetAll)
                .ToListAsync()
                .ConfigureAwait(false);

            var result = new List<TEntity>(entities.Count);

            foreach (var entity in entities)
            {
                result.Add(await AfterActionAsync(entity, Actions.GetAll).ConfigureAwait(false));
            }

            return result.ToArray();
        }

        public virtual async Task<TEntity> UpdateAsync(TEntity entity)
        {
            ArgumentNullException.ThrowIfNull(entity);

            if (entity.Id == Guid.Empty)
                throw new InvalidOperationException("Update requires a valid Id.");

            var working = await BeforeActionAsync(entity, Actions.Update).ConfigureAwait(false);
            var prepared = CloneForEf(working, copyIdentity: true, clearRowVersion: false);

            var existing = await FindForWriteAsync(prepared.Id, Actions.Update).ConfigureAwait(false);

            if (existing == null)
            {
                var entry = CurrentContext.Attach(prepared);
                entry.State = EntityState.Modified;

                ApplyConcurrencyOriginalValue(working, entry.Entity);
                RegisterWriteBack(entity, entry.Entity);

                await AfterActionAsync(entry.Entity, Actions.Update).ConfigureAwait(false);
                return entry.Entity;
            }

            CurrentContext.Entry(existing).CurrentValues.SetValues(prepared);
            ApplyConcurrencyOriginalValue(working, existing);
            RegisterWriteBack(entity, existing);

            await AfterActionAsync(existing, Actions.Update).ConfigureAwait(false);
            return existing;
        }

        public virtual async Task<bool> DeleteAsync(Guid? id)
        {
            if (!id.HasValue || id.Value == Guid.Empty)
                return false;

            var entity = await FindForWriteAsync(id.Value, Actions.Delete).ConfigureAwait(false);

            if (entity == null)
                return false;

            await BeforeActionAsync(entity, Actions.Delete).ConfigureAwait(false);

            EntitySet.Remove(entity);

            await AfterActionAsync(entity, Actions.Delete).ConfigureAwait(false);

            return true;
        }

        public virtual async Task<bool> DeleteAsync(IEnumerable<Guid> ids)
        {
            var idList = ids?
                .Where(x => x != Guid.Empty)
                .Distinct()
                .ToList() ?? new List<Guid>();

            if (idList.Count == 0)
                return true;

            var entities = new List<TEntity>(idList.Count);

            foreach (var id in idList)
            {
                var entity = await FindForWriteAsync(id, Actions.Delete).ConfigureAwait(false);
                if (entity == null)
                    return false;

                entities.Add(entity);
            }

            foreach (var entity in entities)
            {
                await BeforeActionAsync(entity, Actions.Delete).ConfigureAwait(false);
            }

            EntitySet.RemoveRange(entities);

            foreach (var entity in entities)
            {
                await AfterActionAsync(entity, Actions.Delete).ConfigureAwait(false);
            }

            return true;
        }

        /// <summary>
        /// Löscht die genannten Datensätze und liest sie dafür mit einer Abfrage. Anders als
        /// <see cref="DeleteAsync(IEnumerable{Guid})"/> werden Kennungen übergangen, die es nicht mehr gibt.
        /// Schreibt nicht selbst.
        /// </summary>
        internal async Task DeleteExistingAsync(IEnumerable<Guid> ids)
        {
            var existing = await LoadForWriteAsync(ids, Actions.Delete).ConfigureAwait(false);

            foreach (var entity in existing.Values)
            {
                await BeforeActionAsync(entity, Actions.Delete).ConfigureAwait(false);
                EntitySet.Remove(entity);
                await AfterActionAsync(entity, Actions.Delete).ConfigureAwait(false);
            }
        }

        public virtual async Task<int> SaveChangesAsync()
        {
            var result = await CurrentContext.SaveChangesAsync().ConfigureAwait(false);
            WriteBackGeneratedValues();
            return result;
        }

        public virtual async Task<int> CountAsync()
        {
            return await EntitySet.CountAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Legt an oder aktualisiert mehrere Datensätze und liest die vorhandenen dafür mit <b>einer</b> Abfrage statt
        /// je Zeile (AP12). Schreibt nicht selbst.
        /// </summary>
        public virtual async Task<IEnumerable<TEntity>> UpsertAsync(IEnumerable<TEntity> entities)
        {
            ArgumentNullException.ThrowIfNull(entities);

            var list = entities.ToList();
            var known = await LoadForWriteAsync(list.Select(e => e.Id), Actions.Update).ConfigureAwait(false);
            var result = new List<TEntity>(list.Count);

            foreach (var entity in list)
            {
                var (upserted, _) = await UpsertAsync(entity, known.GetValueOrDefault(entity.Id)).ConfigureAwait(false);

                // Steht ein neuer Datensatz zweimal in der Liste, ist er beim zweiten Mal bekannt.
                known[upserted.Id] = upserted;
                result.Add(upserted);
            }

            return result;
        }

        public virtual async Task<(TEntity Entity, bool Created)> UpsertAsync(
            TEntity entity,
            Func<IQueryable<TEntity>, IQueryable<TEntity>>? include = null)
        {
            ArgumentNullException.ThrowIfNull(entity);

            if (entity.Id == Guid.Empty)
            {
                var entry = await InsertAsync(entity).ConfigureAwait(false);
                return (entry.Entity, true);
            }

            var existing = await FindForWriteAsync(entity.Id, Actions.Update, include).ConfigureAwait(false);

            return await UpsertAsync(entity, existing).ConfigureAwait(false);
        }

        private async Task<(TEntity Entity, bool Created)> UpsertAsync(TEntity entity, TEntity? existing)
        {
            if (existing == null)
            {
                var workingInsert = await BeforeActionAsync(entity, Actions.Insert).ConfigureAwait(false);
                if (workingInsert.Id == Guid.Empty)
                    workingInsert.Id = Guid.NewGuid();

                var preparedInsert = CloneForEf(workingInsert, copyIdentity: true, clearRowVersion: true);

                var entry = await EntitySet.AddAsync(preparedInsert).ConfigureAwait(false);

                RegisterWriteBack(entity, entry.Entity);

                await AfterActionAsync(entry.Entity, Actions.Insert).ConfigureAwait(false);

                return (entry.Entity, true);
            }

            var workingUpdate = await BeforeActionAsync(entity, Actions.Update).ConfigureAwait(false);
            var preparedUpdate = CloneForEf(workingUpdate, copyIdentity: true, clearRowVersion: false);

            CurrentContext.Entry(existing).CurrentValues.SetValues(preparedUpdate);
            ApplyConcurrencyOriginalValue(workingUpdate, existing);
            RegisterWriteBack(entity, existing);

            await AfterActionAsync(existing, Actions.Update).ConfigureAwait(false);

            return (existing, false);
        }
    }
}