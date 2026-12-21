import { useEffect, useId, useRef, useState } from 'react';

export default function ConfirmDialog({ title, children, confirmLabel, danger = false, fromPointer, onCancel, onConfirm }) {
  const [hideInitialFocus, setHideInitialFocus] = useState(fromPointer);
  const dialog = useRef(null);
  const id = useId();

  useEffect(() => {
    dialog.current.showModal();
  }, []);

  return (
    <dialog ref={dialog} className="card confirm-dialog"
            aria-labelledby={id} aria-describedby={id + '-description'}
            onClose={event => event.currentTarget.returnValue === 'confirm' ? onConfirm() : onCancel()}>
      <h2 id={id}>{title}</h2>
      <p id={id + '-description'}>{children}</p>
      <form method="dialog">
        <button className="btn-secondary" value="cancel"
                data-hide-focus={hideInitialFocus}
                onKeyDown={() => setHideInitialFocus(false)}
                onBlur={() => setHideInitialFocus(false)}>Cancel</button>
        <button className={danger ? 'btn-primary btn-danger' : 'btn-primary'} value="confirm">{confirmLabel}</button>
      </form>
    </dialog>
  );
}
