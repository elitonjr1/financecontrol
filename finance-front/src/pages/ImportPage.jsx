import { useState } from "react";
import { Link } from "react-router-dom";
import api from "../services/api";
import { errorText } from "../lib/format";

function ImportPage() {
  const [file, setFile] = useState(null);
  const [account, setAccount] = useState(localStorage.getItem("lastImportAccount") ?? "");
  const [isCard, setIsCard] = useState(false);
  const [busy, setBusy] = useState(false);
  const [result, setResult] = useState(null);
  const [error, setError] = useState("");

  const submit = async (e) => {
    e.preventDefault();
    if (!file) return;
    setBusy(true);
    setError("");
    setResult(null);

    const form = new FormData();
    form.append("file", file);
    const params = {};
    if (account.trim()) params.account = account.trim();
    // Só força a convenção de cartão em CSV; OFX já diz o sinal certo.
    if (isCard && file.name.toLowerCase().endsWith(".csv")) params.positiveIsExpense = true;

    try {
      const { data } = await api.post("/import", form, { params });
      setResult(data);
      if (account.trim()) localStorage.setItem("lastImportAccount", account.trim());
      setFile(null);
      e.target.reset();
    } catch (err) {
      setError(errorText(err, "Não consegui importar o arquivo."));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="space-y-4">
      <section className="bg-white rounded-2xl shadow-sm p-4">
        <h1 className="font-semibold text-lg">Importar extrato ou fatura</h1>
        <p className="text-sm text-gray-600 mt-1">
          No app do banco, exporte em <strong>OFX</strong> (melhor) ou <strong>CSV</strong> e salve em Arquivos. Mandar
          o mesmo arquivo de novo não duplica nada.
        </p>

        <form onSubmit={submit} className="mt-4 space-y-3">
          <label className="block">
            <span className="text-sm text-gray-700">Arquivo</span>
            <input
              type="file"
              accept=".ofx,.qfx,.csv,text/csv,application/x-ofx"
              onChange={(e) => setFile(e.target.files?.[0] ?? null)}
              className="mt-1 block w-full text-sm file:mr-3 file:py-2 file:px-3 file:rounded-lg file:border-0 file:bg-blue-50 file:text-blue-700"
              required
            />
          </label>

          <label className="block">
            <span className="text-sm text-gray-700">Conta (opcional)</span>
            <input
              type="text"
              placeholder="Ex.: Nubank cartão"
              value={account}
              onChange={(e) => setAccount(e.target.value)}
              className="mt-1 w-full border rounded-lg p-2"
            />
          </label>

          <label className="flex items-center gap-2 text-sm">
            <input type="checkbox" checked={isCard} onChange={(e) => setIsCard(e.target.checked)} />
            É fatura de cartão em CSV (gastos aparecem positivos)
          </label>

          <button
            type="submit"
            disabled={!file || busy}
            className="w-full bg-blue-600 text-white rounded-xl py-3 font-medium disabled:opacity-50"
          >
            {busy ? "Importando..." : "Importar"}
          </button>
        </form>
      </section>

      {error && <p className="bg-red-50 text-red-700 rounded-xl p-3 text-sm">{error}</p>}

      {result && (
        <section className="bg-white rounded-2xl shadow-sm p-4 space-y-2">
          <h2 className="font-semibold">Pronto</h2>
          <p className="text-sm">
            {result.imported} lançamentos novos em {result.account}
            {result.duplicates > 0 && ` (${result.duplicates} já estavam aqui)`}.
          </p>
          {result.uncategorized > 0 && (
            <p className="text-sm text-gray-600">
              {result.uncategorized} ficaram sem categoria. <Link to="/mes" className="text-blue-600 underline">Corrigir no resumo do mês</Link>.
            </p>
          )}
          {result.alerts?.length > 0 && (
            <ul className="space-y-2 pt-2">
              {result.alerts.map((a) => (
                <li
                  key={`${a.category}-${a.threshold}`}
                  className={`text-sm rounded-xl p-3 ${a.threshold >= 100 ? "bg-red-50 text-red-700" : "bg-amber-50 text-amber-800"}`}
                >
                  {a.text}
                </li>
              ))}
            </ul>
          )}
        </section>
      )}
    </div>
  );
}

export default ImportPage;
