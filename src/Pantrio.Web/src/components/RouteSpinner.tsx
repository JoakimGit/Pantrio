export function RouteSpinner() {
  return (
    <div className="grid min-h-[60vh] place-items-center" role="status" aria-live="polite">
      <span
        className="size-9 animate-spin rounded-full border-[3px] border-border border-t-primary motion-reduce:[animation-duration:1.6s]"
        aria-hidden="true"
      />
      <span className="sr-only">Loading…</span>
    </div>
  );
}
