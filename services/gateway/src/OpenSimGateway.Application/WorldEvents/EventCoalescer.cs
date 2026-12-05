namespace OpenSimGateway.Application.WorldEvents;

/// <summary>
/// Olay katlayıcı (Faz 04 — prompts/04 Görev 5: "Transform event flood'unu
/// sınırlamak için latest-state strategy kullan"): bir gönderim parti aynı
/// entity'ye (avatar/object) ait birden çok olay içeriyorsa yalnız EN YENİSİ
/// korunur; konum olarak ilk görüldüğü sıra korunur. Böylece transform seli
/// (LLUDP AvatarUpdate fırtınası) tekil son-durum olaylarına iner, sıra bozulmaz.
/// Remove olayı en son geldiğeyse doğal olarak kazanır (remove son olaydır).
/// </summary>
public static class EventCoalescer
{
    /// <summary>Bir gönderim partisindeki olayları katlar (saf fonksiyon; test edilebilir).</summary>
    public static IReadOnlyList<WorldEvent> Coalesce(IReadOnlyList<WorldEvent> batch)
    {
        if (batch.Count <= 1)
        {
            return batch;
        }

        // Her anahtar için son olayın indeksini tut; çıktıda anahtar başına 1 olay.
        var latestByKey = new Dictionary<string, int>(batch.Count);
        for (var i = 0; i < batch.Count; i++)
        {
            var key = batch[i].CoalescingKey;
            if (key is not null)
            {
                latestByKey[key] = i; // üstüne yaz: en yeni kazanır
            }
        }

        var result = new List<WorldEvent>(latestByKey.Count + 4);
        var emitted = new HashSet<string>(latestByKey.Count);
        for (var i = 0; i < batch.Count; i++)
        {
            var key = batch[i].CoalescingKey;
            if (key is null)
            {
                result.Add(batch[i]); // katlanmayan tür (chat, session, sistem…) sırasıyla
                continue;
            }

            if (latestByKey[key] == i && emitted.Add(key))
            {
                result.Add(batch[i]); // bu anahtarın en yeni olayı, ilk görüldüğü konumda
            }
        }

        return result;
    }
}
