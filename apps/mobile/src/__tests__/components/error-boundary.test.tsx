import { render, userEvent } from '@testing-library/react-native';
import { Text } from 'react-native';

import { ErrorBoundary } from '@/components/error-boundary';
import type { CrashReporter } from '@/components/crash-reporter';
import { strings } from '@/strings';

/**
 * Kök hata yakalayıcı: render hatası sözleşmeli fallback'e düşer, crash
 * reporter adapter'ine iletilir, "Tekrar dene" state'i sıfırlar.
 * Kurtarılabilir çocuk: bayrağa bağlı hata fırlatır.
 */

let flakyShouldThrow = false;

function Flaky(): React.JSX.Element | null {
  if (flakyShouldThrow) {
    throw new Error('test-patlamasi');
  }
  return <Text>İçerik</Text>;
}

describe('ErrorBoundary', () => {
  let reporter: CrashReporter;

  beforeEach(() => {
    reporter = { report: jest.fn() };
    flakyShouldThrow = false;
    jest.spyOn(console, 'error').mockImplementation(() => {});
  });

  afterEach(() => {
    jest.restoreAllMocks();
  });

  it('hata olmadığında children render edilir', async () => {
    const { getByText } = await render(
      <ErrorBoundary reporter={reporter}>
        <Flaky />
      </ErrorBoundary>,
    );
    expect(getByText('İçerik')).toBeTruthy();
    expect(reporter.report).not.toHaveBeenCalled();
  });

  it('çocuk hata fırlatınca fallback gösterir ve report çağrılır', async () => {
    flakyShouldThrow = true;
    const { getByText, getByTestId } = await render(
      <ErrorBoundary reporter={reporter}>
        <Flaky />
      </ErrorBoundary>,
    );

    expect(getByText(strings.errorBoundary.title)).toBeTruthy();
    expect(getByTestId('error-boundary-retry')).toBeTruthy();
    expect(reporter.report).toHaveBeenCalledTimes(1);
    expect((reporter.report as jest.Mock).mock.calls[0][0]).toBeInstanceOf(Error);
  });

  it('"Tekrar dene" hatayı sıfırlar: artık hata atmayan çocuk render edilir', async () => {
    flakyShouldThrow = true;
    const { getByText, getByTestId } = await render(
      <ErrorBoundary reporter={reporter}>
        <Flaky />
      </ErrorBoundary>,
    );
    expect(getByText(strings.errorBoundary.title)).toBeTruthy();

    // Artık hata fırlatılmayacak — reset gerçekten yeniden denemeli
    flakyShouldThrow = false;
    await userEvent.setup().press(getByTestId('error-boundary-retry'));

    expect(getByText('İçerik')).toBeTruthy();
    expect(reporter.report).toHaveBeenCalledTimes(1);
  });
});
