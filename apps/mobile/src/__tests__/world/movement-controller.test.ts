import { MovementController } from '@/world/movement-controller';

/**
 * Hareket komut denetleyicisi (Faz 08) — saf mantık testleri.
 * Sözleşme: docs/contracts/WEBSOCKET.md avatar.move/look semantiği.
 */
describe('MovementController', () => {
  it('bayrak basımı: bir sonraki tick move komutu üretir (değişiklik anında)', () => {
    const ctrl = new MovementController();
    ctrl.setFlag('forward', true);

    const command = ctrl.tick(1000);
    expect(command).not.toBeNull();
    expect(command!.kind).toBe('move');
    expect(command!.payload).toEqual({
      forward: true,
      backward: false,
      left: false,
      right: false,
      up: false,
      down: false,
      run: false,
      fly: false,
    });
  });

  it('aktif bayrak sürerken resendIntervalMs dolduğunda yeniden gönderilir', () => {
    const ctrl = new MovementController({ resendIntervalMs: 250 });
    ctrl.setFlag('forward', true);
    expect(ctrl.tick(1000)).not.toBeNull(); // değişiklik → anında
    expect(ctrl.tick(1100)).toBeNull(); // 100 ms: henüz yeniden gönderim yok
    expect(ctrl.tick(1200)).toBeNull(); // 200 ms: yok
    const resend = ctrl.tick(1251); // 251 ms: yeniden gönderim
    expect(resend).not.toBeNull();
    expect(resend!.kind).toBe('move');
    expect((resend!.payload as { forward: boolean }).forward).toBe(true);
  });

  it('aktif bayrak yokken tick boş trafik üretmez', () => {
    const ctrl = new MovementController();
    ctrl.setFlag('forward', true);
    ctrl.tick(1000);
    ctrl.setFlag('forward', false);
    expect(ctrl.tick(1100)).not.toBeNull(); // bırakma → false payload'ı
    expect(ctrl.tick(1200)).toBeNull();
    expect(ctrl.tick(5000)).toBeNull(); // 3.8 sn sessizlik: komut yok
  });

  it('aynı durum tekrar set edilirse değişiklik sayılmaz', () => {
    const ctrl = new MovementController();
    ctrl.setFlag('left', true);
    expect(ctrl.tick(1000)).not.toBeNull();
    ctrl.setFlag('left', true); // no-op
    expect(ctrl.tick(1100)).toBeNull();
  });

  it('look: -1..1 aralığına kırpılır ve look komutu üretir', () => {
    const ctrl = new MovementController();
    ctrl.setLook(1.7, -3); // dış aralık → ±1'e kırpılır
    const command = ctrl.tick(1000);
    expect(command).not.toBeNull();
    expect(command!.kind).toBe('look');
    expect(command!.payload).toEqual({ yaw: 1, pitch: -1 });
  });

  it('aynı look değeri tekrar verilirse komut üretilmez', () => {
    const ctrl = new MovementController();
    ctrl.setLook(0.5, 0.5);
    expect(ctrl.tick(1000)).not.toBeNull();
    ctrl.setLook(0.5, 0.5);
    expect(ctrl.tick(1100)).toBeNull();
  });

  it('hem move hem look değişirse önce move üretilir, look ertelenir', () => {
    const ctrl = new MovementController();
    ctrl.setFlag('right', true);
    ctrl.setLook(0.3, 0);

    const first = ctrl.tick(1000);
    expect(first!.kind).toBe('move');

    const second = ctrl.tick(1100);
    expect(second!.kind).toBe('look');
    expect(second!.payload).toEqual({ yaw: 0.3, pitch: 0 });
  });

  it('releaseAll: aktif bayrakları kapatır ve durdurma komutu döndürür', () => {
    const ctrl = new MovementController();
    ctrl.setFlag('forward', true);
    ctrl.setFlag('fly', true);
    ctrl.setLook(0.4, 0.2);
    ctrl.tick(1000);

    const stop = ctrl.releaseAll();
    expect(stop).not.toBeNull();
    expect(stop!.kind).toBe('move');
    expect(Object.values(stop!.payload).every((flag) => flag === false)).toBe(true);
    expect(ctrl.activeFlags().size).toBe(0);
    // Ardından sessizlik: bırakılmış durum.
    expect(ctrl.tick(2000)).toBeNull();
  });

  it('releaseAll: aktif bayrak yokken null döner', () => {
    const ctrl = new MovementController();
    expect(ctrl.releaseAll()).toBeNull();
  });

  it('bilinmeyen bayrak yoksayılır (sözleşme dışı girdi çökertmez)', () => {
    const ctrl = new MovementController();
    // TS düzeyi MovementFlag tipinde; JS düzeyinde tanım dışı değer güvenli olmalı.
    (ctrl as unknown as { setFlag(flag: string, pressed: boolean): void }).setFlag(
      'teleport',
      true,
    );
    expect(ctrl.tick(1000)).toBeNull();
  });
});
