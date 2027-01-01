import { useEffect, useMemo, useState } from "react";
import { Link } from "react-router-dom";
import api from "../services/api";
import MonthPicker from "../components/MonthPicker";
import { brl, currentYearMonth, errorText } from "../lib/format";

const FALLBACK = ["Outros", "Outras receitas"];

function MonthPage() {
  const [ym, setYm] = useState(currentYearMonth());
  const [data, setData] = useState(null);
  const [history, setHistory] = useState([]);
  const [error, setError] = useState("");
  const [uncategorized, setUncategorized] = useState([]);
  const [categories, setCategories] = useState([]);
  const [reload, setReload] = useState(0);

  useEffect(() => {
    setError("");
    api
      .get("/reports/monthly", { params: ym })
      .then((res) => setData(res.data))
      .catch((err) => setError(errorText(err, "Não consegui carregar o resumo.")));

    // Lançamentos importados que caíram em Outros, para corrigir e ensinar a regra.
    api
      .get("/transactions")
      .then((res) =>
        setUncategorized(
          res.data
            .filter((t) => {
              const d = new Date(t.date);
              return (
                d.getFullYear() === ym.year &&
                d.getMonth() + 1 === ym.month &&
                t.externalId &&
                FALLBACK.includes(t.category)
              );
            })
            .sort((a, b) => b.amount - a.amount)
            .slice(0, 15)
        )
      )
      .catch(() => setUncategorized([]));
  }, [ym, reload]);

  useEffect(() => {
    api.get("/reports/history", { params: { months: 6 } }).then((res) => setHistory(res.data)).catch(() => {});
    api.get("/categories").then((res) => setCategories(res.data)).catch(() => {});
  }, [reload]);

  const expenses = useMemo(
    () => (data?.summary.categories ?? []).filter((c) => c.kind === "Expense" && c.total > 0),
    [data]
  );
  const maxHistory = Math.max(1, ...history.map((h) => Math.max(h.income, h.expenses)));

  const recategorize = async (transaction, categoryId) => {
    if (!categoryId) return;
    try {
      await api.patch(`/transactions/${transaction.id}/category`, { categoryId, createRule: true });
      setReload((r) => r + 1);
    } catch (err) {
      setError(errorText(err));
    }
  };

  return (
    <div className="space-y-4">
      <MonthPicker value={ym} onChange={setYm} />

      {error && <p className="bg-red-50 text-red-700 rounded-xl p-3 text-sm">{error}</p>}

      {data && (
        <>
          <section className="grid grid-cols-3 gap-2">
            <Stat label="Entrou" value={data.summary.income} tone="text-green-600" />
            <Stat label="Saiu" value={data.summary.expenses} tone="text-red-600" />
            <Stat
              label="Sobrou"
              value={data.summary.savings}
              tone={data.summary.savings >= 0 ? "text-blue-600" : "text-red-600"}
            />
          </section>

          {data.budget?.savingsGoal != null && (
            <p className="text-sm text-gray-600 px-1">
              Meta de economia: <strong>{brl(data.budget.savingsGoal)}</strong> por mês.{" "}
              {data.summary.savings >= data.budget.savingsGoal ? "Este mês está dentro da meta." : "Ainda abaixo da meta."}
            </p>
          )}

          <section className="bg-white rounded-2xl shadow-sm p-4">
            <h2 className="font-semibold mb-3">Para onde foi o dinheiro</h2>
            {expenses.length === 0 ? (
              <p className="text-sm text-gray-500">
                Nenhum gasto neste mês. <Link to="/importar" className="text-blue-600 underline">Importe um extrato</Link>.
              </p>
            ) : (
              <ul className="space-y-3">
                {expenses.map((c) => (
                  <li key={c.category}>
                    <div className="flex justify-between text-sm">
                      <span>{c.category}</span>
                      <span className="font-medium">{brl(c.total)}</span>
                    </div>
                    <div className="h-2 bg-gray-100 rounded-full mt-1">
                      <div className="h-2 bg-blue-500 rounded-full" style={{ width: `${Math.min(100, c.percentOfExpenses)}%` }} />
                    </div>
                    <span className="text-xs text-gray-500">{c.percentOfExpenses}% dos gastos</span>
                  </li>
                ))}
              </ul>
            )}
          </section>

          {uncategorized.length > 0 && (
            <section className="bg-white rounded-2xl shadow-sm p-4">
              <h2 className="font-semibold">Sem categoria</h2>
              <p className="text-xs text-gray-500 mb-3">
                Escolha a categoria uma vez e o app aprende para os próximos extratos.
              </p>
              <ul className="divide-y">
                {uncategorized.map((t) => (
                  <li key={t.id} className="py-2 flex items-center gap-2">
                    <div className="flex-1 min-w-0">
                      <p className="text-sm truncate">{t.description}</p>
                      <p className="text-xs text-gray-500">{brl(t.amount)}</p>
                    </div>
                    <select
                      className="text-sm border rounded-lg p-1 max-w-[45%]"
                      defaultValue=""
                      onChange={(e) => recategorize(t, e.target.value)}
                    >
                      <option value="" disabled>Categoria</option>
                      {categories
                        .filter((c) => c.kind === (t.type === "Expense" ? "Expense" : "Income") || c.kind === "Ignore")
                        .map((c) => (
                          <option key={c.id} value={c.id}>{c.name}</option>
                        ))}
                    </select>
                  </li>
                ))}
              </ul>
            </section>
          )}
        </>
      )}

      {history.length > 0 && (
        <section className="bg-white rounded-2xl shadow-sm p-4">
          <h2 className="font-semibold mb-3">Últimos meses</h2>
          <div className="flex items-end justify-between gap-2 h-32">
            {history.map((h) => (
              <div key={`${h.year}-${h.month}`} className="flex-1 flex flex-col items-center gap-1">
                <div className="flex items-end gap-0.5 h-24">
                  <div className="w-2.5 bg-green-500 rounded-t" style={{ height: `${(h.income / maxHistory) * 100}%` }} />
                  <div className="w-2.5 bg-red-400 rounded-t" style={{ height: `${(h.expenses / maxHistory) * 100}%` }} />
                </div>
                <span className="text-[10px] text-gray-500">{String(h.month).padStart(2, "0")}/{String(h.year).slice(2)}</span>
              </div>
            ))}
          </div>
          <p className="text-xs text-gray-500 mt-2">Verde: entradas. Vermelho: saídas.</p>
        </section>
      )}
    </div>
  );
}

function Stat({ label, value, tone }) {
  return (
    <div className="bg-white rounded-2xl shadow-sm p-3">
      <p className="text-xs text-gray-500">{label}</p>
      <p className={`font-semibold text-sm ${tone}`}>{brl(value)}</p>
    </div>
  );
}

export default MonthPage;
