let context = null;
let enabled = false;

const EFFECTS = {
  step: [[165, 0, 0.055]],
  blocked: [[110, 0, 0.09]],
  hurt: [[145, 0, 0.08], [95, 0.075, 0.11]],
  pickup: [[440, 0, 0.07], [660, 0.065, 0.09]],
  heal: [[330, 0, 0.08], [494, 0.07, 0.1]],
  stairs: [[294, 0, 0.09], [392, 0.08, 0.09], [523, 0.16, 0.12]],
  hint: [[523, 0, 0.07], [659, 0.07, 0.1]],
  victory: [[523, 0, 0.1], [659, 0.1, 0.1], [784, 0.2, 0.18]],
  defeat: [[392, 0, 0.1], [294, 0.1, 0.12], [196, 0.22, 0.18]],
};

export async function setSoundEnabled(value) {
  if (!value) {
    enabled = false;
    return true;
  }

  const AudioContextType = window.AudioContext;
  if (!AudioContextType) return false;

  if (!context) context = new AudioContextType();
  await context.resume();
  enabled = true;
  return true;
}

export function playEffect(name) {
  if (!enabled || !context) return;
  const notes = EFFECTS[name];
  if (!notes) throw new Error(`Unknown sound effect: ${name}`);

  for (const [frequency, delay, duration] of notes) {
    const start = context.currentTime + delay;
    const oscillator = context.createOscillator();
    const gain = context.createGain();
    oscillator.type = 'sine';
    oscillator.frequency.setValueAtTime(frequency, start);
    gain.gain.setValueAtTime(0.0001, start);
    gain.gain.exponentialRampToValueAtTime(0.035, start + 0.008);
    gain.gain.exponentialRampToValueAtTime(0.0001, start + duration);
    oscillator.connect(gain);
    gain.connect(context.destination);
    oscillator.start(start);
    oscillator.stop(start + duration + 0.01);
  }
}
