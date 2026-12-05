/**
 * Crash reporting adapter arayüzü (prompts/05 Görev 7).
 *
 * Faz 05'te üretim adapter'i yoktur (Sentry vb. sonraki fazlarda karar);
 * arayüz şimdiden sabitlenir ki ErrorBoundary ve çağıranlar provider
 * değişikliğinden etkilenmesin (adapter deseni — AGENTS.md §2.5 ruhu).
 *
 * Gizlilik: report'a giren bağlam gizli veri İÇERMEZ; bağlayan adapter
 * kendi sözleşmesine göre ek filtreleme yapar (lib/logger redaksiyonu
 * önerilen yöntemdir).
 */

export type CrashReportContext = Record<string, unknown>;

export interface CrashReporter {
  /** Yakalanan beklenmedik hatayı raporlar. */
  report(error: Error, context?: CrashReportContext): void;
}

/** Hiçbir şey yapmayan adapter (Faz 05 varsayılanı). */
export const noopCrashReporter: CrashReporter = {
  report() {
    // Bilinçli olarak boş: raporlama fazında bağlanır.
  },
};

/** Aktif crash reporter — sonraki fazlarda üretim adapter'ine değiştirilir. */
export const crashReporter: CrashReporter = noopCrashReporter;
