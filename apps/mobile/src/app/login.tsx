import { Link, router, Stack } from 'expo-router';
import { useState } from 'react';
import { Pressable, StyleSheet, TextInput, View } from 'react-native';

import { ScreenContainer } from '@/components/screen-container';
import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { Spacing } from '@/constants/theme';
import { useAuthStore } from '@/state/auth-store';
import { strings } from '@/strings';
import { hasLoginErrors, validateLoginForm, type LoginValidation } from '@/validation/login';

/**
 * Giriş ekranı (docs/05_UI_UX.md 'Giriş / hesap bağlama'; prompts/05 Görev 3).
 *
 * - Form doğrulaması saf fonksiyonla (validation/login), hata mesajları i18n
 *   anahtarlarından gelir.
 * - Kimlik doğrulama: gateway'in YALNIZCA Development ortamında açık olan
 *   /dev/login ucu (kullanıcıya açıkça duyurulur). Üretim auth'u ilerleyen
 *   fazlarda farklı uçla bağlanacak.
 * - Hata durumları ayrıştırılır: offline / hatalı kimlik / beklenmedik hata.
 * - Gizlilik: parola alanı secureTextEntry; kimlik bilgileri loglanmaz.
 */
export default function LoginScreen() {
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [fieldErrors, setFieldErrors] = useState<LoginValidation>({});
  const login = useAuthStore((state) => state.login);
  const authStatus = useAuthStore((state) => state.status);
  const loginError = useAuthStore((state) => state.loginError);
  const submitting = authStatus === 'loggingIn';

  const handleSubmit = async (): Promise<void> => {
    const errors = validateLoginForm(username, password);
    setFieldErrors(errors);
    if (hasLoginErrors(errors)) {
      return;
    }
    const ok = await login(username.trim(), password);
    if (ok) {
      router.replace('/home');
    }
  };

  return (
    <ScreenContainer>
      <Stack.Screen options={{ title: strings.nav.login, headerShown: false }} />
      <ThemedText type="subtitle" style={styles.title}>
        {strings.login.title}
      </ThemedText>

      <ThemedView type="backgroundElement" style={styles.notice}>
        <ThemedText type="small" themeColor="textSecondary">
          {strings.login.devAuthNotice}
        </ThemedText>
      </ThemedView>

      <View style={styles.form}>
        <View style={styles.field}>
          <ThemedText type="smallBold" nativeID="login-username-label">
            {strings.login.usernameLabel}
          </ThemedText>
          <TextInput
            accessibilityLabel={strings.login.usernameLabel}
            accessibilityLabelledBy="login-username-label"
            autoCapitalize="none"
            autoCorrect={false}
            onChangeText={setUsername}
            style={styles.input}
            testID="login-username-input"
            textContentType="username"
            value={username}
          />
          {fieldErrors.username !== undefined ? (
            <ThemedText type="small" style={styles.fieldError} testID="login-username-error">
              {strings.login.errors.username[fieldErrors.username]}
            </ThemedText>
          ) : null}
        </View>

        <View style={styles.field}>
          <ThemedText type="smallBold" nativeID="login-password-label">
            {strings.login.passwordLabel}
          </ThemedText>
          <TextInput
            accessibilityLabel={strings.login.passwordLabel}
            accessibilityLabelledBy="login-password-label"
            onChangeText={setPassword}
            secureTextEntry
            style={styles.input}
            testID="login-password-input"
            textContentType="password"
            value={password}
          />
          {fieldErrors.password !== undefined ? (
            <ThemedText type="small" style={styles.fieldError} testID="login-password-error">
              {strings.login.errors.password[fieldErrors.password]}
            </ThemedText>
          ) : null}
        </View>

        {loginError !== null ? (
          <ThemedView
            type="backgroundSelected"
            style={styles.errorBanner}
            testID="login-error-banner"
          >
            <ThemedText type="small">{strings.login.loginError[loginError]}</ThemedText>
          </ThemedView>
        ) : null}

        <Pressable
          accessibilityRole="button"
          accessibilityState={{ disabled: submitting }}
          disabled={submitting}
          onPress={() => {
            void handleSubmit();
          }}
          style={[styles.button, submitting ? styles.buttonDisabled : null]}
          testID="login-submit"
        >
          <ThemedText type="smallBold">
            {submitting ? strings.login.submitting : strings.login.submit}
          </ThemedText>
        </Pressable>
      </View>

      <Link href="/" style={styles.link}>
        <ThemedText type="linkPrimary">{strings.login.back}</ThemedText>
      </Link>
    </ScreenContainer>
  );
}

const styles = StyleSheet.create({
  title: {
    marginBottom: Spacing.three,
  },
  notice: {
    borderRadius: 12,
    padding: Spacing.three,
    marginBottom: Spacing.three,
  },
  form: {
    gap: Spacing.three,
  },
  field: {
    gap: Spacing.one,
  },
  input: {
    borderWidth: 1,
    borderColor: '#9CA3AF',
    borderRadius: 12,
    paddingHorizontal: Spacing.three,
    paddingVertical: Spacing.two,
    fontSize: 16,
    minHeight: 44,
    color: '#000000',
  },
  fieldError: {
    color: '#EF4444',
  },
  errorBanner: {
    borderRadius: 12,
    padding: Spacing.three,
  },
  button: {
    borderRadius: 12,
    borderWidth: 1,
    borderColor: '#3c87f7',
    paddingVertical: Spacing.two + 4,
    alignItems: 'center',
  },
  buttonDisabled: {
    opacity: 0.5,
  },
  link: {
    marginTop: Spacing.four,
  },
});
