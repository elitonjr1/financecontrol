import api from "./api";

const urlBase64ToUint8Array = (base64) => {
  const padding = "=".repeat((4 - (base64.length % 4)) % 4);
  const raw = atob((base64 + padding).replace(/-/g, "+").replace(/_/g, "/"));
  return Uint8Array.from([...raw].map((c) => c.charCodeAt(0)));
};

/** true quando o app está aberto pela tela inicial (no iPhone, só assim o push funciona). */
export const isStandalone = () =>
  window.matchMedia?.("(display-mode: standalone)").matches || window.navigator.standalone === true;

export const isIos = () => /iphone|ipad|ipod/i.test(window.navigator.userAgent);

export const pushSupported = () =>
  "serviceWorker" in navigator && "PushManager" in window && "Notification" in window;

export const currentSubscription = async () => {
  if (!pushSupported()) return null;
  const registration = await navigator.serviceWorker.ready;
  return registration.pushManager.getSubscription();
};

/** Pede permissão e registra este aparelho. Precisa ser chamado a partir de um toque do usuário. */
export const enablePush = async () => {
  if (!pushSupported()) throw new Error("Este navegador não suporta notificações.");

  const permission = await Notification.requestPermission();
  if (permission !== "granted") throw new Error("Você não permitiu as notificações.");

  const { data } = await api.get("/push/public-key");
  const registration = await navigator.serviceWorker.ready;
  const subscription =
    (await registration.pushManager.getSubscription()) ||
    (await registration.pushManager.subscribe({
      userVisibleOnly: true,
      applicationServerKey: urlBase64ToUint8Array(data.publicKey),
    }));

  await api.post("/push/subscribe", subscription.toJSON());
  return subscription;
};

export const disablePush = async () => {
  const subscription = await currentSubscription();
  if (!subscription) return;
  await api.post("/push/unsubscribe", { endpoint: subscription.endpoint });
  await subscription.unsubscribe();
};

export const sendTestPush = () => api.post("/push/test");
