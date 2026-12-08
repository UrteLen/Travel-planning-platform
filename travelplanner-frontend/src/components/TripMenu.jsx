import { useEffect, useRef, useState } from 'react';

export default function TripMenu({ items, active, onSelect }) {
  const [open, setOpen] = useState(false);
  const wrapRef = useRef(null);
  const buttonRef = useRef(null);
  const itemRefs = useRef([]);
  const current = items.find(item => item.id === active) || items[0];

  useEffect(() => {
    if (!open) return undefined;
    function onPointerDown(event) {
      if (wrapRef.current && !wrapRef.current.contains(event.target)) setOpen(false);
    }
    document.addEventListener('mousedown', onPointerDown);
    return () => document.removeEventListener('mousedown', onPointerDown);
  }, [open]);

  useEffect(() => {
    if (!open) return;
    const activeIndex = Math.max(0, items.findIndex(item => item.id === active));
    itemRefs.current[activeIndex]?.focus();
  }, [open, items, active]);

  function close(returnFocus) {
    setOpen(false);
    if (returnFocus) buttonRef.current?.focus();
  }

  function onButtonKeyDown(event) {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      setOpen(true);
    }
  }

  function onMenuKeyDown(event) {
    const count = items.length;
    const index = itemRefs.current.findIndex(node => node === document.activeElement);
    let next = null;
    if (event.key === 'ArrowDown') next = (index + 1) % count;
    else if (event.key === 'ArrowUp') next = (index - 1 + count) % count;
    else if (event.key === 'Home') next = 0;
    else if (event.key === 'End') next = count - 1;
    else if (event.key === 'Escape') {
      event.preventDefault();
      close(true);
      return;
    } else if (event.key === 'Tab') {
      setOpen(false);
      return;
    }
    if (next !== null) {
      event.preventDefault();
      itemRefs.current[next]?.focus();
    }
  }

  return (
    <div className="menu-wrap" ref={wrapRef}>
      <button
        type="button"
        className="menu-button"
        ref={buttonRef}
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={() => setOpen(value => !value)}
        onKeyDown={onButtonKeyDown}
      >
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="#2F6DB8" strokeWidth="2.2" strokeLinecap="round" aria-hidden="true"><path d="M4 7h16M4 12h16M4 17h16" /></svg>
        {current.label}
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="#2F6DB8" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6" /></svg>
      </button>
      {open && (
        <div className="menu-panel" role="menu" onKeyDown={onMenuKeyDown}>
          {items.map((item, i) => (
            <button
              key={item.id}
              ref={node => { itemRefs.current[i] = node; }}
              type="button"
              role="menuitem"
              tabIndex={-1}
              className={`menu-item ${item.id === active ? 'active' : ''}`}
              onClick={() => { onSelect(item.id); close(true); }}
            >
              {item.label}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
