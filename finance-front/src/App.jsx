import { useState, useEffect } from "react";
import { BrowserRouter, RouterProvider } from "react-router-dom";
import api from "./services/api";
import Login from "./components/Login";
import Sidebar from "./components/Siderbar/Sidebar";
import Router from "./components/Router/Router";
import BottomNav from "./components/BottomNav";

function App() {
  const [refresh, setRefresh] = useState(false);
  const [loggedIn, setLoggedIn] = useState(false);

  useEffect(() => {
    const token = localStorage.getItem("token");
    if (token) {
      api.defaults.headers.common["Authorization"] = `Bearer ${token}`;
      setLoggedIn(true);
    }
  }, []);

  const handleAdd = () => setRefresh((r) => !r);

  const handleLogout = () => {
    localStorage.removeItem("token");
    delete api.defaults.headers.common["Authorization"];
    setLoggedIn(false);
  };

  if (!loggedIn) return <Login onLogin={() => setLoggedIn(true)} />;

  return (
    <BrowserRouter>
      <div className="flex h-[100dvh]">
        {/* No computador, barra lateral; no celular, abas embaixo (BottomNav). */}
        <div className="hidden md:block">
          <Sidebar onAdd={handleAdd} onLogout={handleLogout} />
        </div>
        <main
          className="flex-1 overflow-y-auto bg-blue-50 md:bg-blue-200 p-4 pb-28 md:pb-4"
          style={{ paddingTop: "max(1rem, env(safe-area-inset-top))" }}
        >
          <div className="max-w-xl mx-auto md:max-w-none">
            <Router refresh={refresh} onLogout={handleLogout}></Router>
          </div>
        </main>
        <BottomNav />
      </div>
    </BrowserRouter>
  );
}

export default App;
