using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PigFarmAI.Web.Data;
using PigFarmAI.Web.Models.Entities;

namespace PigFarmAI.Web.Services;

public sealed record EffectiveAiSettings(bool Enabled, string Model);

public sealed class AiRuntimeSettings(ApplicationDbContext db, IOptions<OpenAiOptions> defaults)
{
    private Task<EffectiveAiSettings>? snapshot;

    public Task<EffectiveAiSettings> GetAsync(CancellationToken ct = default) => snapshot ??= LoadAsync(ct);

    private async Task<EffectiveAiSettings> LoadAsync(CancellationToken ct)
    {
        var saved = await db.CauHinhHeThongs.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == CauHinhHeThong.SingletonId, ct);
        return new EffectiveAiSettings(saved?.BatTroLyAI ?? true, saved?.MoHinhAI ?? defaults.Value.Model);
    }
}
