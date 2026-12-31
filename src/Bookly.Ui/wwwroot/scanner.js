// Barcode scanner for the camera. ZXing is loaded on first use only (about 1 MB).
let zxing;
let session = null;

// Safari and the home screen app on the iPhone ask for permission again on every request, unless
// a capture is still running. There the camera stays reserved for a while after scanning.
// Only Safari's engine, which all iPhone browsers use, knows navigator.standalone.
const keepsCamera = 'standalone' in navigator;
const reserveMs = 5 * 60 * 1000;
let reserved = null;

function reserve(stream) {
  dropReserved();
  stream.getTracks().forEach((track) => (track.enabled = false));
  reserved = { stream, timer: setTimeout(dropReserved, reserveMs) };
}

function dropReserved() {
  if (!reserved) return;
  clearTimeout(reserved.timer);
  stopTracks(reserved.stream);
  reserved = null;
}

/** Returns the reserved camera, or null if there is none or the system ended it meanwhile. */
function takeReserved() {
  if (!reserved?.stream.active) return null;
  const { stream, timer } = reserved;
  clearTimeout(timer);
  reserved = null;
  stream.getTracks().forEach((track) => (track.enabled = true));
  return stream;
}

function stopTracks(stream) {
  stream.getTracks().forEach((track) => track.stop());
}

async function openCamera() {
  return takeReserved() ?? navigator.mediaDevices.getUserMedia({
    audio: false,
    video: { facingMode: 'environment', width: { ideal: 1280 }, height: { ideal: 720 } },
  });
}

function loadZxing() {
  zxing ??= new Promise((resolve, reject) => {
    const script = document.createElement('script');
    script.src = 'vendor/zxing/zxing-reader.js';
    script.onload = () => {
      const lib = window.ZXingWASM;
      lib.prepareZXingModule({
        overrides: { locateFile: (path) => new URL(`vendor/zxing/${path}`, document.baseURI).href },
      });
      resolve(lib);
    };
    script.onerror = () => {
      zxing = undefined;
      reject(new Error('Scanner konnte nicht geladen werden.'));
    };
    document.head.append(script);
  });
  return zxing;
}

const errorTexts = {
  NotAllowedError: 'Der Kamerazugriff ist nicht erlaubt. Bitte in den Browser-Einstellungen freigeben.',
  NotFoundError: 'Auf diesem Gerät wurde keine Kamera gefunden.',
  NotReadableError: 'Die Kamera wird gerade von einer anderen App verwendet.',
};

/** Starts the camera; resolves to null or to an error text for the user. */
export async function start(video, dotnet) {
  stop();
  if (!navigator.mediaDevices?.getUserMedia) {
    return 'Die Kamera steht nur über HTTPS zur Verfügung.';
  }

  const current = { running: true, stream: null, audio: null, hintTimer: 0 };
  session = current;

  try {
    const [lib, stream] = await Promise.all([
      loadZxing(),
      openCamera().then((s) => (current.stream = s)),
    ]);
    if (!current.running) {
      release(current);
      return null;
    }
    video.srcObject = stream;
    await video.play();
    // Safari allows sound without a direct tap only while the camera is running
    if (!navigator.vibrate) current.audio = new AudioContext();
    scan(lib, video, dotnet, current);
    return null;
  } catch (error) {
    // The camera may still open after the scanner library failed
    current.running = false;
    release(current);
    if (session === current) session = null;
    return errorTexts[error.name] ?? 'Die Kamera konnte nicht gestartet werden.';
  }
}

/** Stops scanning; returns whether the camera stays reserved for the next scan. */
export function stop() {
  if (!session) return reserved !== null;
  session.running = false;
  release(session);
  session = null;
  return reserved !== null;
}

function release(current) {
  if (current.stream) {
    if (keepsCamera && current.stream.active) reserve(current.stream);
    else stopTracks(current.stream);
    current.stream = null;
  }
  // The search stops the camera with the first code, so let the beep finish
  const { audio } = current;
  if (audio) setTimeout(() => audio.close(), 300);
  current.audio = null;
}

/** Confirms a recognized code at once, before the book is looked up. */
function confirmScan(video, current) {
  const camera = video.parentElement;
  camera.classList.add('is-recognized');
  clearTimeout(current.hintTimer);
  current.hintTimer = setTimeout(() => camera.classList.remove('is-recognized'), 1500);

  // Safari on the iPhone cannot vibrate, so it beeps instead
  if (navigator.vibrate) navigator.vibrate(200);
  else if (current.audio) beep(current.audio);
}

function beep(audio) {
  // A blocked sound must not stop the scanner
  audio.resume().catch(() => {});
  const tone = audio.createOscillator();
  const volume = audio.createGain();
  const end = audio.currentTime + 0.15;
  tone.frequency.value = 1000;
  volume.gain.setValueAtTime(0.2, audio.currentTime);
  volume.gain.exponentialRampToValueAtTime(0.001, end);
  tone.connect(volume).connect(audio.destination);
  tone.start();
  tone.stop(end);
}

async function scan(lib, video, dotnet, current) {
  const canvas = document.createElement('canvas');
  const context = canvas.getContext('2d', { willReadFrequently: true });
  let lastCode = null;

  while (current.running && video.isConnected) {
    if (video.videoWidth) {
      canvas.width = video.videoWidth;
      canvas.height = video.videoHeight;
      context.drawImage(video, 0, 0);
      const image = context.getImageData(0, 0, canvas.width, canvas.height);
      try {
        const results = await lib.readBarcodes(image, { formats: ['EAN13'], maxNumberOfSymbols: 1 });
        const code = results.find((r) => /^97[89]\d{10}$/.test(r.text))?.text;
        // The same book usually stays in view for many frames
        if (code && code !== lastCode && current.running) {
          lastCode = code;
          confirmScan(video, current);
          await dotnet.invokeMethodAsync('OnScannedAsync', code);
        }
      } catch (error) {
        // Happens when the page was left meanwhile
        console.warn('Scan abgebrochen', error);
        if (session === current) stop();
        return;
      }
    }
    await new Promise((resolve) => setTimeout(resolve, 120));
  }
  if (session === current) stop();
}
