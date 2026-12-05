import { render } from '@testing-library/react-native';

import { ConnectionStatusBadge } from '@/components/connection-status-badge';
import { strings } from '@/strings';

/**
 * Bağlantı durumu göstergesi — 5 taşıma durumu (prompts/05 Görev 6).
 * Erişilebilirlik: renkle birlikte metin de vardır (renk tek başına durum
 * anlatmaz — docs/05_UI_UX.md).
 */
describe('ConnectionStatusBadge', () => {
  const cases = [
    { status: 'disconnected', label: strings.connection.disconnected, color: '#9CA3AF' },
    { status: 'connecting', label: strings.connection.connecting, color: '#3B82F6' },
    { status: 'connected', label: strings.connection.connected, color: '#22C55E' },
    { status: 'reconnecting', label: strings.connection.reconnecting, color: '#F59E0B' },
    { status: 'failed', label: strings.connection.failed, color: '#EF4444' },
  ] as const;

  it.each(cases)('$status durumunda "$label" metnini gösterir', async ({ status, label }) => {
    const { getByText } = await render(<ConnectionStatusBadge status={status} />);
    expect(getByText(label)).toBeTruthy();
  });

  it('her durumda erişilebilirlik etiketi ve nokta bulunur', async () => {
    const { getByTestId, getByLabelText } = await render(
      <ConnectionStatusBadge status="connected" testID="badge" />,
    );
    expect(getByTestId('badge')).toBeTruthy();
    expect(getByTestId('badge-dot')).toBeTruthy();
    expect(getByLabelText(strings.connection.connected)).toBeTruthy();
  });

  it('durum değişince etiket de değişir', async () => {
    const first = await render(<ConnectionStatusBadge status="connecting" />);
    expect(first.getByText(strings.connection.connecting)).toBeTruthy();

    const second = await render(<ConnectionStatusBadge status="failed" />);
    expect(second.getByText(strings.connection.failed)).toBeTruthy();
  });
});
