using System.Globalization;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>
/// Polls each partner's inbox folder and hands every finished file to <see cref="EdiInboundProcessor"/>, one at a time in name order.
/// A file whose size changed since the previous poll is still being written and waits. A processed file moves to <c>processed/</c>,
/// one that made processing throw moves to <c>failed/</c>, both under a timestamp prefix.
/// </summary>
public sealed class EdiInboxWatcher(
    IServiceScopeFactory scopes,
    PartnerDirectory partners,
    EdiOptions options,
    TimeProvider clock,
    ILogger<EdiInboxWatcher> logger) : BackgroundService
{
    private static readonly string[] Extensions = [".edi", ".x12", ".txt", ".850"];

    private readonly Dictionary<string, long> lastSizes = new(StringComparer.Ordinal);

    private readonly HashSet<string> stuck = new(StringComparer.Ordinal);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.WatchInbox)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PollOnceAsync(stoppingToken);
                await Task.Delay(options.PollInterval, clock, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "The EDI inbox watcher hit an error and will try again");
                await Task.Delay(options.PollInterval, clock, stoppingToken);
            }
        }
    }

    /// <summary>Looks at every partner's inbox once and processes the files that have stopped growing.</summary>
    public async Task PollOnceAsync(CancellationToken cancellationToken)
    {
        stuck.RemoveWhere(path => !File.Exists(path));
        foreach (PartnerRuntime partner in partners.All())
        {
            string inbox = options.InboxFolder(partner.Profile.Id);
            if (!Directory.Exists(inbox))
            {
                continue;
            }

            IEnumerable<FileInfo> files = new DirectoryInfo(inbox).EnumerateFiles()
                .Where(file => Extensions.Contains(file.Extension, StringComparer.OrdinalIgnoreCase))
                .OrderBy(file => file.Name, StringComparer.Ordinal);
            foreach (FileInfo file in files)
            {
                if (!stuck.Contains(file.FullName) && IsStable(file))
                {
                    await ProcessFileAsync(partner.Profile.Id, file, cancellationToken);
                }
            }
        }
    }

    private bool IsStable(FileInfo file)
    {
        string key = file.FullName;
        bool stable = lastSizes.TryGetValue(key, out long previous) && previous == file.Length;
        lastSizes[key] = file.Length;
        return stable;
    }

    private async Task ProcessFileAsync(string partnerId, FileInfo file, CancellationToken cancellationToken)
    {
        string folder = "processed";
        try
        {
            string content = await File.ReadAllTextAsync(file.FullName, cancellationToken);
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IEdiInboundProcessor>().ProcessAsync(partnerId, file.Name, content, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            folder = "failed";
            logger.LogError(exception, "EDI file {File} from {Partner} could not be processed", file.Name, partnerId);
        }

        try
        {
            Move(partnerId, file, folder);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            stuck.Add(file.FullName);
            logger.LogError(exception, "EDI file {File} from {Partner} was handled but could not be moved to {Folder}; it stays in the inbox and is not read again", file.Name, partnerId, folder);
        }
    }

    private void Move(string partnerId, FileInfo file, string folder)
    {
        string target = Path.Combine(options.InboxFolder(partnerId), folder);
        Directory.CreateDirectory(target);
        string stamp = clock.GetUtcNow().UtcDateTime.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        File.Move(file.FullName, Path.Combine(target, $"{stamp}-{file.Name}"), overwrite: true);
        lastSizes.Remove(file.FullName);
    }
}
