import { IoChevronBack, IoChevronForward } from "react-icons/io5";
import { addMonths, monthLabel } from "../lib/format";

function MonthPicker({ value, onChange }) {
  return (
    <div className="flex items-center justify-between bg-white rounded-2xl shadow-sm px-2 py-2">
      <button
        type="button"
        aria-label="Mês anterior"
        className="p-2 rounded-full active:bg-gray-100"
        onClick={() => onChange(addMonths(value, -1))}
      >
        <IoChevronBack size={20} />
      </button>
      <span className="font-semibold capitalize">{monthLabel(value.year, value.month)}</span>
      <button
        type="button"
        aria-label="Próximo mês"
        className="p-2 rounded-full active:bg-gray-100"
        onClick={() => onChange(addMonths(value, 1))}
      >
        <IoChevronForward size={20} />
      </button>
    </div>
  );
}

export default MonthPicker;
