import { act, fireEvent, render, waitFor } from '@testing-library/react-native';

import { MovementHud } from '@/components/world/movement-hud';
import { strings } from '@/strings';
import { MovementController, type MovementTickCommand } from '@/world/movement-controller';

/**
 * Hareket HUD (Faz 08) — basılı tutma → avatar.move komutu hattı.
 * Komut gönderimi enjekte edilir (onCommand); protokol test edilmez.
 */
describe('MovementHud', () => {
  it('tüm yön düğmeleri ve Koş/Uç görünür', async () => {
    const { getByText } = await render(<MovementHud onCommand={() => undefined} />);
    expect(getByText(`▲ ${strings.world.movement.forward}`)).toBeTruthy();
    expect(getByText(`▼ ${strings.world.movement.backward}`)).toBeTruthy();
    expect(getByText(`◀ ${strings.world.movement.left}`)).toBeTruthy();
    expect(getByText(`▶ ${strings.world.movement.right}`)).toBeTruthy();
    expect(getByText(`⤒ ${strings.world.movement.up}`)).toBeTruthy();
    expect(getByText(`⤓ ${strings.world.movement.down}`)).toBeTruthy();
    expect(getByText(strings.world.movement.run)).toBeTruthy();
    expect(getByText(strings.world.movement.fly)).toBeTruthy();
  });

  it('basılı tutma: pressIn/pressOut ile tek move komutu üretilir', async () => {
    const commands: MovementTickCommand[] = [];
    const { getByTestId } = await render(
      <MovementHud tickIntervalMs={20} onCommand={(c) => commands.push(c)} />,
    );

    const forward = getByTestId('hud-forward');
    fireEvent(forward, 'pressIn');
    await waitFor(() => {
      expect(commands.some((c) => c.kind === 'move' && c.payload.forward === true)).toBe(true);
    });

    fireEvent(forward, 'pressOut');
    await waitFor(() => {
      expect(commands.some((c) => c.kind === 'move' && c.payload.forward === false)).toBe(true);
    });
  });

  it('Koş toggle: açma ve kapama komutları', async () => {
    const commands: MovementTickCommand[] = [];
    const { getByTestId } = await render(
      <MovementHud tickIntervalMs={20} onCommand={(c) => commands.push(c)} />,
    );

    const run = getByTestId('hud-run');
    fireEvent.press(run);
    await waitFor(() => {
      expect(commands.some((c) => c.kind === 'move' && c.payload.run === true)).toBe(true);
    });
    fireEvent.press(run);
    await waitFor(() => {
      expect(commands.some((c) => c.kind === 'move' && c.payload.run === false)).toBe(true);
    });
  });

  it('disabled iken girdi komut üretmez', async () => {
    const commands: MovementTickCommand[] = [];
    const { getByTestId } = await render(
      <MovementHud disabled tickIntervalMs={20} onCommand={(c) => commands.push(c)} />,
    );

    fireEvent(getByTestId('hud-forward'), 'pressIn');
    await new Promise((resolve) => setTimeout(resolve, 60));
    expect(commands).toEqual([]);
  });

  it('enjekte edilmiş controller: basılı tutma komutları + çıkışta bırakılır', async () => {
    jest.useFakeTimers();
    try {
      const commands: MovementTickCommand[] = [];
      const ctrl = new MovementController();
      const api = await render(
        <MovementHud controller={ctrl} tickIntervalMs={20} onCommand={(c) => commands.push(c)} />,
      );
      expect(ctrl.activeFlags().size).toBe(0); // enjekte örnek: boş başlangıç

      fireEvent(api.getByTestId('hud-left'), 'pressIn');
      act(() => {
        jest.advanceTimersByTime(40); // tick → left=true komutu
      });
      expect(commands.some((c) => c.kind === 'move' && c.payload.left === true)).toBe(true);
      expect(ctrl.activeFlags().has('left')).toBe(true); // durum paylaşıldı

      api.unmount(); // cleanup → releaseAll → durdurma komutu
      // React 18: unmount cleanup'i async flush eder — beklemeden assert edilmez.
      await act(async () => {
        await Promise.resolve();
      });
      expect(ctrl.activeFlags().size).toBe(0);
      expect(commands.some((c) => c.kind === 'move' && c.payload.left === false)).toBe(true);
    } finally {
      jest.useRealTimers();
    }
  });
});
