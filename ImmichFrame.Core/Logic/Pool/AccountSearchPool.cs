using ImmichFrame.Core.Api;
using ImmichFrame.Core.Helpers;
using ImmichFrame.Core.Interfaces;
using ImmichFrame.Core.Models;

namespace ImmichFrame.Core.Logic.Pool;

public class AccountSearchPool(
    IApiCache apiCache,
    ImmichApi immichApi,
    IAccountSettings accountSettings,
    string imageOrder = ImageOrderMode.Random) : IAssetPool
{
    private const int PageSize = 100;

    private readonly SemaphoreSlim _queueLock = new(1, 1);
    private readonly Queue<AssetResponseDto> _queue = new();
    private string? _cursor;

    public async Task<long> GetAssetCount(CancellationToken ct = default)
    {
        var tagIds = await ResolveTagIds(ct);
        if (SearchFilters.HasConfiguredSource(accountSettings) && !SearchFilters.HasMatchingBranch(accountSettings, tagIds))
        {
            return 0;
        }

        var filter = SearchFilters.ForAccount(accountSettings, tagIds);
        return await apiCache.GetOrAddAsync("stats", async () =>
        {
            var stats = await immichApi.SearchAssetStatisticsAsync(new StatisticsSearchDto
            {
                Filter = filter
            }, ct);
            return stats.Total;
        });
    }

    public async Task<IEnumerable<AssetResponseDto>> GetAssets(int requested, CancellationToken ct = default)
    {
        var tagIds = await ResolveTagIds(ct);
        if (SearchFilters.HasConfiguredSource(accountSettings) && !SearchFilters.HasMatchingBranch(accountSettings, tagIds))
        {
            return [];
        }

        if (!ImageOrderMode.IsOrdered(imageOrder))
        {
            return await immichApi.SearchRandomAsync(new RandomSearchDto
            {
                Size = requested,
                WithExif = true,
                WithPeople = true,
                Filter = SearchFilters.ForAccount(accountSettings, tagIds)
            }, ct);
        }

        return await GetOrderedAssets(requested, tagIds, ct);
    }

    /// <summary>
    /// Serves the library in a stable order. Assets are fetched page by page in
    /// chronological order and handed out one at a time; after the last page the
    /// next request starts a new pass. In shuffle mode every page is shuffled
    /// before it is queued, so each pass is a fresh shuffle without repeats.
    /// </summary>
    private async Task<IEnumerable<AssetResponseDto>> GetOrderedAssets(
        int requested,
        IReadOnlyCollection<Guid> tagIds,
        CancellationToken ct)
    {
        await _queueLock.WaitAsync(ct);
        try
        {
            while (_queue.Count < requested)
            {
                var response = await immichApi.SearchAssetsAsync(null, null, new MetadataSearchDto
                {
                    Cursor = _cursor,
                    Size = PageSize,
                    OrderBy = new SearchOrder
                    {
                        Field = SearchOrderField.LocalDateTime,
                        Direction = AssetOrder.Asc
                    },
                    WithExif = true,
                    WithPeople = true,
                    Filter = SearchFilters.ForAccount(accountSettings, tagIds)
                }, ct);

                var items = response?.Assets?.Items;
                if (items == null || items.Count == 0)
                {
                    // End of the library: the next request starts a new pass
                    _cursor = null;
                    break;
                }

                var batch = ImageOrderMode.IsShuffle(imageOrder) ? items.Shuffle().ToList() : items;
                foreach (var asset in batch)
                {
                    _queue.Enqueue(asset);
                }

                var nextCursor = response!.Assets.NextCursor;
                if (string.IsNullOrEmpty(nextCursor))
                {
                    // Last page of this pass; don't fetch page 1 again in the same call
                    _cursor = null;
                    break;
                }
                _cursor = nextCursor;
            }

            var result = new List<AssetResponseDto>(Math.Min(requested, _queue.Count));
            while (result.Count < requested && _queue.Count > 0)
            {
                result.Add(_queue.Dequeue());
            }

            return result;
        }
        finally
        {
            _queueLock.Release();
        }
    }

    private async Task<IReadOnlyList<Guid>> ResolveTagIds(CancellationToken ct)
    {
        if (accountSettings.Tags is not { Count: > 0 } values)
        {
            return [];
        }

        var allTags = await apiCache.GetOrAddAsync($"allTags_{accountSettings.ImmichServerUrl}",
            () => immichApi.GetAllTagsAsync(ct));
        var tagValueToTag = allTags.ToDictionary(t => t.Value);
        return values
            .Where(tagValueToTag.ContainsKey)
            .Select(value => tagValueToTag[value].Id)
            .ToList();
    }
}
