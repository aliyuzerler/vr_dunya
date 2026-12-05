import {
  hasLoginErrors,
  PASSWORD_MAX_LENGTH,
  PASSWORD_MIN_LENGTH,
  USERNAME_MAX_LENGTH,
  USERNAME_MIN_LENGTH,
  validateLoginForm,
} from '@/validation/login';

describe('validateLoginForm', () => {
  it('geçerli kullanıcı adı ve parolada hata üretmez', () => {
    expect(validateLoginForm('ayse', 'parola123')).toEqual({});
  });

  it('boş alanlarda required hatası verir', () => {
    expect(validateLoginForm('   ', '')).toEqual({ username: 'required', password: 'required' });
  });

  it('yalnızca boşluklardan oluşan kullanıcı adını required sayar', () => {
    expect(validateLoginForm('  ', 'parola123')).toEqual({ username: 'required' });
  });

  it('kısa kullanıcı adı için tooShort hatası verir', () => {
    expect(validateLoginForm('ab', 'parola123')).toEqual({ username: 'tooShort' });
  });

  it('kısa parola için tooShort hatası verir', () => {
    expect(validateLoginForm('ayse', '12345')).toEqual({ password: 'tooShort' });
  });

  it('çok uzun kullanıcı adı için tooLong hatası verir', () => {
    const long = 'a'.repeat(USERNAME_MAX_LENGTH + 1);
    expect(validateLoginForm(long, 'parola123')).toEqual({ username: 'tooLong' });
  });

  it('çok uzun parola için tooLong hatası verir', () => {
    const long = 'p'.repeat(PASSWORD_MAX_LENGTH + 1);
    expect(validateLoginForm('ayse', long)).toEqual({ password: 'tooLong' });
  });

  it('sınır değerler geçerlidir (min/max dahil)', () => {
    expect(
      validateLoginForm('a'.repeat(USERNAME_MIN_LENGTH), 'p'.repeat(PASSWORD_MIN_LENGTH)),
    ).toEqual({});
    expect(
      validateLoginForm('a'.repeat(USERNAME_MAX_LENGTH), 'p'.repeat(PASSWORD_MAX_LENGTH)),
    ).toEqual({});
  });

  it('kullanıcı adındaki boşlukları kırpıp değerlendirir', () => {
    expect(validateLoginForm('  ayse  ', 'parola123')).toEqual({});
  });
});

describe('hasLoginErrors', () => {
  it('boş doğrulama sonucunda false döner', () => {
    expect(hasLoginErrors({})).toBe(false);
  });

  it('herhangi bir alan hatasında true döner', () => {
    expect(hasLoginErrors({ username: 'required' })).toBe(true);
    expect(hasLoginErrors({ password: 'tooShort' })).toBe(true);
  });
});
