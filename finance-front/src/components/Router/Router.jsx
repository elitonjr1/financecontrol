// src/components/Router/Routes.jsx
import { Routes, Route, Navigate } from "react-router-dom";
import Dashboard from "../Dashboard";
import TransactionList from "../TransactionList";
import MonthPage from "../../pages/MonthPage";
import ImportPage from "../../pages/ImportPage";
import BudgetsPage from "../../pages/BudgetsPage";
import SettingsPage from "../../pages/SettingsPage";

// No celular (app instalado) a tela inicial é o resumo do mês; no computador, o dashboard antigo.
const isMobile = () => window.matchMedia?.("(max-width: 767px)").matches;

const Router = ({ refresh, onLogout }) => (
  <Routes>
    <Route path="/" element={isMobile() ? <Navigate to="/mes" replace /> : <Dashboard refresh={refresh} />} />
    <Route path="/transactions" element={<TransactionList />} />
    <Route path="/mes" element={<MonthPage />} />
    <Route path="/importar" element={<ImportPage />} />
    <Route path="/metas" element={<BudgetsPage />} />
    <Route path="/ajustes" element={<SettingsPage onLogout={onLogout} />} />
    <Route path="*" element={<Navigate to="/" replace />} />
  </Routes>
);

export default Router;
