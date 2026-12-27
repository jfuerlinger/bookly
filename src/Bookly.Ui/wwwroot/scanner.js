// Barcode scanner for the camera. ZXing is loaded on first use only (about 1 MB).
let zxing;
let session = null;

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

  const current = { running: true, stream: null };
  session = current;

  try {
    const [lib, stream] = await Promise.all([
      loadZxing(),
      navigator.mediaDevices.getUserMedia({
        audio: false,
        video: { facingMode: 'environment', width: { ideal: 1280 }, height: { ideal: 720 } },
      }).then((s) => (current.stream = s)),
    ]);
    if (!current.running) {
      release(current);
      return null;
    }
    video.srcObject = stream;
    await video.play();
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

export function stop() {
  if (!session) return;
  session.running = false;
  release(session);
  session = null;
}

function release(current) {
  current.stream?.getTracks().forEach((track) => track.stop());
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
          navigator.vibrate?.(60);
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
