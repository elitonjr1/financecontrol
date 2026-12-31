import { useEffect, useState } from "react";
import api from "../services/api";
import { currentSubscription, disablePush, enablePush, isIos, isStandalone, pushSupported, sendTestPush } from "../services/push";
import { ESSENTIALITY, errorText } from "../lib/format";

function SettingsPage({ onLogout }) {
  return (
    <div className="space-y-4">
      <GoalForm />
      <Notifications />
      <Categories />
      <button type="button" onClick={onLogout} className="w-full bg-white text-red-600 rounded-2xl shadow-sm py-3 font-medium">
        Sair
      </button>
    </div>
  );
}

function GoalForm() {
  const [form, setForm] = useState({ monthlyAmount: "", monthlyIncome: "", historyMonths: "3" });
  const [saved, setSaved] = useState("");
  const [error, setError] = useState("");

  useEffect(() => {
    api
      .get("/budgets/goal")
      .then(({ data }) =>
        setForm({
          monthlyAmount: String(data.monthlyAmount ?? ""),
          monthlyIncome: data.monthlyIncome != null ? String(data.monthlyIncome) : "",
          historyMonths: String(data.historyMonths ?? 3),
        })
      )
      .catch(() => {});
  }, []);

  const save = async (e) => {
    e.preventDefault();
    setSaved("");
    setError("");
    try {
      await api.put("/budgets/goal", {
        monthlyAmount: Number(form.monthlyAmount || 0),
        monthlyIncome: form.monthlyIncome === "" ? null : Number(form.monthlyIncome),
        historyMonths: Number(form.historyMonths || 3),
      });
      try {
        const { data } = await api.post("/budgets/generate");
        setSaved(data.message);
      } catch (err) {
        setSaved("Meta salva. " + errorText(err, ""));
      }
    } catch (err) {
      setError(errorText(err));
    }
  };

  const set = (key) => (e) => setForm((f) => ({ ...f, [key]: e.target.value }));

  return (
    <form onSubmit={save} className="bg-white rounded-2xl shadow-sm p-4 space-y-3">
      <h1 className="font-semibold text-lg">Meta de economia</h1>
      <label className="block">
        <span className="text-sm text-gray-700">Quanto quero guardar por mês (R$)</span>
        <input type="number" inputMode="decimal" min="0" required value={form.monthlyAmount} onChange={set("monthlyAmount")} className="mt-1 w-full border rounded-lg p-2" />
      </label>
      <label className="block">
        <span className="text-sm text-gray-700">Minha renda mensal (R$, opcional)</span>
        <input type="number" inputMode="decimal" min="0" placeholder="Em branco: uso as receitas importadas" value={form.monthlyIncome} onChange={set("monthlyIncome")} className="mt-1 w-full border rounded-lg p-2" />
      </label>
      <label className="block">
        <span className="text-sm text-gray-700">Meses usados na média</span>
        <select value={form.historyMonths} onChange={set("historyMonths")} className="mt-1 w-full border rounded-lg p-2">
          {[1, 2, 3, 4, 6, 12].map((n) => (
            <option key={n} value={n}>{n}</option>
          ))}
        </select>
      </label>
      <button type="submit" className="w-full bg-blue-600 text-white rounded-xl py-3 font-medium">
        Salvar e recalcular limites
      </button>
      {saved && <p className="text-sm bg-blue-50 text-blue-800 rounded-xl p-3">{saved}</p>}
      {error && <p className="text-sm bg-red-50 text-red-700 rounded-xl p-3">{error}</p>}
    </form>
  );
}

function Notifications() {
  const [enabled, setEnabled] = useState(false);
  const [info, setInfo] = useState("");
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    currentSubscription().then((s) => setEnabled(!!s)).catch(() => {});
  }, []);

  const toggle = async () => {
    setBusy(true);
    setInfo("");
    try {
      if (enabled) {
        await disablePush();
        setEnabled(false);
        setInfo("Notificações desligadas neste aparelho.");
      } else {
        await enablePush();
        setEnabled(true);
        setInfo("Pronto. Você vai ser avisado aos 80% e aos 100% de cada limite.");
      }
    } catch (err) {
      setInfo(err?.response ? errorText(err) : err.message);
    } finally {
      setBusy(false);
    }
  };

  const test = async () => {
    try {
      const { data } = await sendTestPush();
      setInfo(data.delivered > 0 ? "Notificação de teste enviada." : "Nenhum aparelho recebeu. Ligue as notificações primeiro.");
    } catch (err) {
      setInfo(errorText(err));
    }
  };

  const needsInstall = isIos() && !isStandalone();

  return (
    <section className="bg-white rounded-2xl shadow-sm p-4 space-y-3">
      <h2 className="font-semibold">Avisos de limite</h2>

      {needsInstall ? (
        <div className="text-sm text-gray-700 space-y-1">
          <p>No iPhone, as notificações só funcionam com o app na tela inicial:</p>
          <ol className="list-decimal pl-5 space-y-1">
            <li>No Safari, toque em Compartilhar.</li>
            <li>Escolha "Adicionar à Tela de Início".</li>
            <li>Abra o FinanceControl pelo ícone e volte aqui.</li>
          </ol>
        </div>
      ) : !pushSupported() ? (
        <p className="text-sm text-gray-600">Este navegador não suporta notificações.</p>
      ) : (
        <>
          <button
            type="button"
            onClick={toggle}
            disabled={busy}
            className={`w-full rounded-xl py-3 font-medium disabled:opacity-50 ${enabled ? "bg-gray-100 text-gray-800" : "bg-blue-600 text-white"}`}
          >
            {enabled ? "Desligar notificações" : "Ligar notificações"}
          </button>
          {enabled && (
            <button type="button" onClick={test} className="w-full text-sm text-blue-600 py-1">
              Mandar uma notificação de teste
            </button>
          )}
        </>
      )}
      {info && <p className="text-sm text-gray-700">{info}</p>}
    </section>
  );
}

function Categories() {
  const [categories, setCategories] = useState([]);
  const [error, setError] = useState("");

  useEffect(() => {
    api.get("/categories").then((res) => setCategories(res.data)).catch((err) => setError(errorText(err)));
  }, []);

  const update = async (category, essentiality) => {
    try {
      const { data } = await api.put(`/categories/${category.id}`, { name: category.name, kind: category.kind, essentiality });
      setCategories((list) => list.map((c) => (c.id === data.id ? { ...c, essentiality: data.essentiality } : c)));
    } catch (err) {
      setError(errorText(err));
    }
  };

  const expenses = categories.filter((c) => c.kind === "Expense");

  return (
    <section className="bg-white rounded-2xl shadow-sm p-4">
      <h2 className="font-semibold">O que é essencial para você</h2>
      <p className="text-xs text-gray-500 mb-3">
        Para bater a meta, o app corta primeiro das categorias supérfluas. Mude aqui e recalcule os limites.
      </p>
      {error && <p className="text-sm text-red-700 mb-2">{error}</p>}
      <ul className="divide-y">
        {expenses.map((c) => (
          <li key={c.id} className="py-2 flex items-center justify-between gap-2">
            <span className="text-sm">{c.name}</span>
            <select
              value={c.essentiality}
              onChange={(e) => update(c, Number(e.target.value))}
              className="text-sm border rounded-lg p-1"
            >
              {ESSENTIALITY.map((e) => (
                <option key={e.value} value={e.value}>{e.label}</option>
              ))}
            </select>
          </li>
        ))}
      </ul>
    </section>
  );
}

export default SettingsPage;
