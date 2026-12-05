/**
 * Giriş formu doğrulaması (prompts/05 "Login ekranı validation test").
 *
 * Saf fonksiyon: UI'dan bağımsız, i18n anahtar döndürür (ekranlar
 * strings.ts ile eşler). Kurallar:
 * - Kullanıcı adı: zorunlu, 3–64 karakter (boşluklar kırpılır).
 * - Parola: zorunlu, 6–1024 karakter.
 */

export type LoginField = 'username' | 'password';
export type LoginFieldError = 'required' | 'tooShort' | 'tooLong';
export type LoginValidation = Partial<Record<LoginField, LoginFieldError>>;

export const USERNAME_MIN_LENGTH = 3;
export const USERNAME_MAX_LENGTH = 64;
export const PASSWORD_MIN_LENGTH = 6;
export const PASSWORD_MAX_LENGTH = 1024;

export function validateLoginForm(username: string, password: string): LoginValidation {
  const errors: LoginValidation = {};
  const trimmedUsername = username.trim();
  if (trimmedUsername.length === 0) {
    errors.username = 'required';
  } else if (trimmedUsername.length < USERNAME_MIN_LENGTH) {
    errors.username = 'tooShort';
  } else if (trimmedUsername.length > USERNAME_MAX_LENGTH) {
    errors.username = 'tooLong';
  }

  if (password.length === 0) {
    errors.password = 'required';
  } else if (password.length < PASSWORD_MIN_LENGTH) {
    errors.password = 'tooShort';
  } else if (password.length > PASSWORD_MAX_LENGTH) {
    errors.password = 'tooLong';
  }
  return errors;
}

export function hasLoginErrors(errors: LoginValidation): boolean {
  return errors.username !== undefined || errors.password !== undefined;
}
