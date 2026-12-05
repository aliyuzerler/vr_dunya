/**
 * Gizlilik-güvenli uygulama içi loglayıcı (prompts/05 Görev 7).
 *
 * Kurallar (AGENTS.md §4/§6 + prompts/05 "Secret/token loglanmaz"):
 * - Yalnızca geliştirme derlemesinde konsola yazar (__DEV__); üretimde sessiz.
 * - Loga giren her veri `redactSecrets` süzgecinden geçer: anahtar adı
 *   token/password/secret/authorization/credential içeren alanlar ve
 *   "Bearer ..." biçimli değerler maskelenir.
 * - Katı bir kural: erişim anahtarı, OpenSim parolası, capability URL gibi
 *   gizli değerler çağıran tarafça loga hiç sokulmaz; bu katman son savunmadır.
 */

export type LogLevel = 'debug' | 'info' | 'warn' | 'error';

export type LogData = Record<string, unknown>;

/** Maskelenmiş değerin görünür karşılığı. */
const REDACTED = '[redacted]';

/** Gizli kabul edilen anahtar adı deseni. */
const SECRET_KEY_PATTERN =
  /(token|password|passwd|secret|authorization|credential|apikey|api_key)/i;

/** Erişim anahtarı taşıyan metin parçası deseni. */
const BEARER_PATTERN = /\bBearer\s+\S+/gi;

/** Bir metinden gizli kalıntıları temizler (idempotent). */
export function redactText(input: string): string {
  return input.replace(BEARER_PATTERN, `Bearer ${REDACTED}`);
}

/**
 * Rastgele veriyi loglamaya güvenli hâle getirir: nesneler derinliğine
 * taranır, gizli anahtarlar maskelenir, döngüsel referanslar kesilir.
 */
export function redactSecrets(value: unknown, depth = 0): unknown {
  if (depth > 6) {
    return '[deep]';
  }
  if (typeof value === 'string') {
    return redactText(value);
  }
  if (value === null || typeof value !== 'object') {
    return value;
  }
  if (Array.isArray(value)) {
    return value.map((item) => redactSecrets(item, depth + 1));
  }
  const source = value as Record<string, unknown>;
  const result: Record<string, unknown> = {};
  for (const [key, inner] of Object.entries(source)) {
    result[key] = SECRET_KEY_PATTERN.test(key) ? REDACTED : redactSecrets(inner, depth + 1);
  }
  return result;
}

export interface LogSink {
  write(level: LogLevel, scope: string, message: string, data?: LogData): void;
}

/** Üretim konsolu (yalnızca geliştirme derlemesinde kullanılır). */
export const consoleSink: LogSink = {
  write(level, scope, message, data) {
    const line = `[${scope}] ${message}`;
    if (data === undefined) {
      console[level](line);
    } else {
      console[level](line, data);
    }
  },
};

const sinkNoop: LogSink = {
  write() {
    // Üretimde sessiz: log katmanı çıktı üretmez (crash reporter ayrı bağlanır).
  },
};

export class PrivacySafeLogger {
  constructor(private readonly sink: LogSink) {}

  private emit(level: LogLevel, scope: string, message: string, data?: LogData): void {
    const safeData = data === undefined ? undefined : (redactSecrets(data) as LogData);
    this.sink.write(level, scope, message, safeData);
  }

  debug(scope: string, message: string, data?: LogData): void {
    this.emit('debug', scope, message, data);
  }

  info(scope: string, message: string, data?: LogData): void {
    this.emit('info', scope, message, data);
  }

  warn(scope: string, message: string, data?: LogData): void {
    this.emit('warn', scope, message, data);
  }

  error(scope: string, message: string, data?: LogData): void {
    this.emit('error', scope, message, data);
  }
}

/** Uygulama genelinde tek loglayıcı; geliştirme derlemesinde konsola yazar. */
export const logger = new PrivacySafeLogger(__DEV__ ? consoleSink : sinkNoop);
