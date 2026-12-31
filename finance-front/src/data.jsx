import {
  FaHome,
  FaCog,
  FaChartPie,
  FaTasks,
  FaFileImport,
  FaBullseye,
} from "react-icons/fa";

export const menuItems = [
  { icon: <FaHome />, text: "Home", path: "/" },
  { icon: <FaTasks />, text: "Transactions", path: "/transactions" },
  { icon: <FaChartPie />, text: "Resumo do mês", path: "/mes" },
  { icon: <FaFileImport />, text: "Importar", path: "/importar" },
  { icon: <FaBullseye />, text: "Metas", path: "/metas" },
  { icon: <FaCog />, text: "Ajustes", path: "/ajustes" },
];
