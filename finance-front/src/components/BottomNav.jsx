import { NavLink } from "react-router-dom";
import { IoPieChartOutline, IoCloudUploadOutline, IoSpeedometerOutline, IoSettingsOutline } from "react-icons/io5";

const tabs = [
  { to: "/mes", label: "Mês", icon: IoPieChartOutline },
  { to: "/importar", label: "Importar", icon: IoCloudUploadOutline },
  { to: "/metas", label: "Metas", icon: IoSpeedometerOutline },
  { to: "/ajustes", label: "Ajustes", icon: IoSettingsOutline },
];

/** Barra de abas do celular. No computador quem navega é a barra lateral. */
function BottomNav() {
  return (
    <nav
      className="md:hidden fixed bottom-0 inset-x-0 bg-white border-t border-gray-200 flex justify-around z-20"
      style={{ paddingBottom: "env(safe-area-inset-bottom)" }}
    >
      {tabs.map(({ to, label, icon: Icon }) => (
        <NavLink
          key={to}
          to={to}
          className={({ isActive }) =>
            `flex flex-col items-center gap-0.5 py-2 px-3 text-xs ${isActive ? "text-blue-600" : "text-gray-500"}`
          }
        >
          <Icon size={24} />
          {label}
        </NavLink>
      ))}
    </nav>
  );
}

export default BottomNav;
