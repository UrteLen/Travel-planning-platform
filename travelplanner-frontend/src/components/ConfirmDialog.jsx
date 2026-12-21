import { useEffect, useId, useRef } from 'react';

export default function ConfirmDialog({ title, children, confirmLabel, danger = false, onCancel, onConfirm }) {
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
        <button className="btn-secondary" value="cancel">Cancel</button>
        <button className={danger ? 'btn-primary btn-danger' : 'btn-primary'} value="confirm">{confirmLabel}</button>
      </form>
    </dialog>
  );
}
