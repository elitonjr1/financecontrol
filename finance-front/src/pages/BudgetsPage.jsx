import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import api from "../services/api";
import MonthPicker from "../components/MonthPicker";
import { brl, currentYearMonth, errorText } from "../lib/format";

const barColor = { ok: "bg-green-500", perto: "bg-amber-500", estourou: "bg-red-500" };

function BudgetsPage() {
  const [ym, setYm] = useState(currentYearMonth());
  const [status, setStatus] = useState(null);
  const [alerts, setAlerts] = useState([]);
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [editing, setEditing] = useState(null);
  const [reload, setReload] = useState(0);

  useEffect(() => {
    setError("");
    api.get("/budgets", { params: ym }).then((res) => setStatus(res.data)).catch((err) => setError(errorText(err)));
    api.get("/budgets/alerts", { params: ym }).then((res) => setAlerts(res.data)).catch(() => setAlerts([]));
  }, [ym, reload]);

  const generate = async () => {
    setBusy(true);
    setError("");
    try {
      const { data } = await api.post("/budgets/generate", null, { params: ym });
      setMessage(data.message);
      setReload((r) => r + 1);
    } catch (err) {
      setError(errorText(err, "Não consegui calcular os limites."));
    } finally {
      setBusy(false);
    }
  };

  const saveLimit = async (line, value) => {
    try {
      if (value === "") {
        await api.delete(`/budgets/${line.categoryId}`, { params: ym });
      } else {
        await api.put(`/budgets/${line.categoryId}`, { limit: Number(value) }, { params: ym });
      }
      setEditing(null);
      setReload((r) => r + 1);
    } catch (err) {
      setError(errorText(err));
    }
  };

  const lines = status?.lines ?? [];

  return (
    <div className="space-y-4">
      <MonthPicker value={ym} onChange={setYm} />

      {error && <p className="bg-red-50 text-red-700 rounded-xl p-3 text-sm">{error}</p>}
      {message && <p className="bg-blue-50 text-blue-800 rounded-xl p-3 text-sm">{message}</p>}

      {status && (
        <section className="bg-white rounded-2xl shadow-sm p-4">
          <div className="flex justify-between items-baseline">
            <h1 className="font-semibold text-lg">Limites do mês</h1>
            {status.savingsGoal != null && <span className="text-xs text-gray-500">Meta: guardar {brl(status.savingsGoal)}</span>}
          </div>
          {lines.length > 0 && (
            <p className="text-sm text-gray-600 mt-1">
              Gastou {brl(status.totalSpent)} de {brl(status.totalLimit)} nas categorias com limite.
            </p>
          )}

          {lines.length === 0 ? (
            <p className="text-sm text-gray-600 mt-3">
              Ainda não há limites. Defina quanto quer guardar em <Link to="/ajustes" className="text-blue-600 underline">Ajustes</Link>,
              importe pelo menos um mês e toque em calcular.
            </p>
          ) : (
            <ul className="space-y-4 mt-4">
              {lines.map((l) => (
                <li key={l.categoryId}>
                  <div className="flex justify-between text-sm">
                    <span>
                      {l.category}
                      {l.isManual && <span className="ml-1 text-xs text-gray-400">(fixo)</span>}
                    </span>
                    <button type="button" className="font-medium" onClick={() => setEditing(l.categoryId)}>
                      {brl(l.spent)} / {brl(l.limit)}
                    </button>
                  </div>
                  <div className="h-2.5 bg-gray-100 rounded-full mt-1 overflow-hidden">
                    <div className={`h-2.5 ${barColor[l.status]}`} style={{ width: `${Math.min(100, l.percent)}%` }} />
                  </div>
                  <div className="flex justify-between text-xs text-gray-500 mt-0.5">
                    <span>{l.percent}% usado</span>
                    <span>{l.remaining >= 0 ? `Restam ${brl(l.remaining)}` : `Passou ${brl(-l.remaining)}`}</span>
                  </div>
                  {editing === l.categoryId && (
                    <LimitEditor line={l} onSave={(v) => saveLimit(l, v)} onCancel={() => setEditing(null)} />
                  )}
                </li>
              ))}
            </ul>
          )}

          <button
            type="button"
            onClick={generate}
            disabled={busy}
            className="w-full mt-5 bg-blue-600 text-white rounded-xl py-3 font-medium disabled:opacity-50"
          >
            {busy ? "Calculando..." : lines.length ? "Recalcular limites" : "Calcular limites"}
          </button>
          <p className="text-xs text-gray-500 mt-2">
            O cálculo usa a média dos últimos meses e corta primeiro das categorias menos essenciais. Toque num valor para
            fixar o limite à mão.
          </p>
        </section>
      )}

      {alerts.length > 0 && (
        <section className="bg-white rounded-2xl shadow-sm p-4">
          <h2 className="font-semibold mb-2">Avisos</h2>
          <ul className="space-y-2">
            {alerts.map((a) => (
              <li
                key={a.id}
                className={`text-sm rounded-xl p-3 ${a.threshold >= 100 ? "bg-red-50 text-red-700" : "bg-amber-50 text-amber-800"}`}
              >
                {a.text}
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  );
}

function LimitEditor({ line, onSave, onCancel }) {
  const [value, setValue] = useState(String(Math.round(line.limit)));
  return (
    <div className="mt-2 flex gap-2 items-center">
      <input
        type="number"
        inputMode="decimal"
        min="0"
        value={value}
        onChange={(e) => setValue(e.target.value)}
        className="flex-1 border rounded-lg p-2 text-sm"
      />
      <button type="button" className="text-sm bg-blue-600 text-white rounded-lg px-3 py-2" onClick={() => onSave(value)}>
        Salvar
      </button>
      {line.isManual && (
        <button type="button" className="text-sm text-gray-600 px-2" onClick={() => onSave("")}>
          Automático
        </button>
      )}
      <button type="button" className="text-sm text-gray-500 px-2" onClick={onCancel}>
        Cancelar
      </button>
    </div>
  );
}

export default BudgetsPage;
