namespace X32Mixer.Storage;

public interface IConnectionStore
{
    Task<IReadOnlyList<SavedConsoleConnection>> ListAsync(CancellationToken cancellationToken = default);
    Task<SavedConsoleConnection?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SavedConsoleConnection> UpsertAsync(SavedConsoleConnection connection, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
