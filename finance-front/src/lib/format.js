const brlFormat = new Intl.NumberFormat("pt-BR", { style: "currency", currency: "BRL" });

export const brl = (value) => brlFormat.format(Number(value ?? 0));

export const MONTHS = [
  "janeiro", "fevereiro", "março", "abril", "maio", "junho",
  "julho", "agosto", "setembro", "outubro", "novembro", "dezembro",
];

export const monthLabel = (year, month) => `${MONTHS[month - 1]} de ${year}`;

export const currentYearMonth = () => {
  const now = new Date();
  return { year: now.getFullYear(), month: now.getMonth() + 1 };
};

export const addMonths = ({ year, month }, delta) => {
  const d = new Date(year, month - 1 + delta, 1);
  return { year: d.getFullYear(), month: d.getMonth() + 1 };
};

export const errorText = (err, fallback = "Algo deu errado. Tente de novo.") => {
  const data = err?.response?.data;
  if (typeof data === "string" && data.length > 0 && data.length < 300) return data;
  if (data?.title) return data.title;
  return fallback;
};

export const ESSENTIALITY = [
  { value: 1, label: "Supérfluo" },
  { value: 2, label: "Pouco essencial" },
  { value: 3, label: "Médio" },
  { value: 4, label: "Importante" },
  { value: 5, label: "Essencial" },
];
