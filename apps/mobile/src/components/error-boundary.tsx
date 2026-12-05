import { Component, type ErrorInfo, type PropsWithChildren, type ReactNode } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';

import { ThemedText } from '@/components/themed-text';
import { ThemedView } from '@/components/themed-view';
import { crashReporter } from '@/components/crash-reporter';
import { Spacing } from '@/constants/theme';
import { strings } from '@/strings';

interface ErrorBoundaryProps extends PropsWithChildren {
  /** Yakalanan hata raporunun gönderileceği adapter (varsayılan: global). */
  reporter?: typeof crashReporter;
}

interface ErrorBoundaryState {
  hasError: boolean;
  message: string | null;
}

/**
 * Kök hata yakalayıcı (prompts/05 Görev 7): beklenmedik render hatasında
 * çökmek yerine sözleşmeli bir hata ekranı + "Tekrar dene" gösterir;
 * hata crash reporter adapter'ine iletilir.
 */
export class ErrorBoundary extends Component<ErrorBoundaryProps, ErrorBoundaryState> {
  state: ErrorBoundaryState = { hasError: false, message: null };

  static getDerivedStateFromError(error: Error): ErrorBoundaryState {
    return { hasError: true, message: error.message };
  }

  componentDidCatch(error: Error, info: ErrorInfo): void {
    (this.props.reporter ?? crashReporter).report(error, {
      componentStack: info.componentStack ?? null,
    });
  }

  private reset = (): void => {
    this.setState({ hasError: false, message: null });
  };

  render(): ReactNode {
    if (!this.state.hasError) {
      return this.props.children;
    }
    return (
      <ThemedView style={styles.container}>
        <ThemedText type="subtitle" style={styles.title}>
          {strings.errorBoundary.title}
        </ThemedText>
        <ThemedText themeColor="textSecondary" style={styles.body}>
          {strings.errorBoundary.body}
        </ThemedText>
        {this.state.message !== null ? (
          <View style={styles.messageBox} testID="error-boundary-message">
            <ThemedText type="small">{this.state.message}</ThemedText>
          </View>
        ) : null}
        <Pressable
          accessibilityRole="button"
          onPress={this.reset}
          style={styles.button}
          testID="error-boundary-retry"
        >
          <ThemedText type="smallBold">{strings.errorBoundary.retry}</ThemedText>
        </Pressable>
      </ThemedView>
    );
  }
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: Spacing.five,
    gap: Spacing.two,
  },
  title: {
    textAlign: 'center',
  },
  body: {
    textAlign: 'center',
  },
  messageBox: {
    borderRadius: 12,
    padding: Spacing.three,
    maxWidth: 480,
  },
  button: {
    borderRadius: 12,
    borderWidth: 1,
    borderColor: '#3c87f7',
    paddingVertical: Spacing.two,
    paddingHorizontal: Spacing.four,
    marginTop: Spacing.one,
  },
});
