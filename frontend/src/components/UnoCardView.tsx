import type { MouseEventHandler, PointerEventHandler } from 'react';
import { UNO_COLOR_META, UNO_VALUE_DISPLAY, type UnoCard } from '../types/uno';

interface UnoCardViewProps {
  card: UnoCard;
  selected?: boolean;
  playable?: boolean;
  dimmed?: boolean;
  dragging?: boolean;
  disabled?: boolean;
  inHand?: boolean;
  cardRef?: (el: HTMLButtonElement | null) => void;
  onClick?: () => void;
  onPointerDown?: PointerEventHandler<HTMLButtonElement>;
  onContextMenu?: MouseEventHandler<HTMLButtonElement>;
}

export function UnoCardView({
  card,
  selected = false,
  playable = false,
  dimmed = false,
  dragging = false,
  disabled = false,
  inHand = false,
  cardRef,
  onClick,
  onPointerDown,
  onContextMenu,
}: UnoCardViewProps) {
  const display = UNO_VALUE_DISPLAY[card.value];
  const colorMeta = UNO_COLOR_META[card.color];
  const interactive = (Boolean(onClick) || Boolean(onPointerDown)) && !disabled;

  return (
    <button
      ref={cardRef}
      type="button"
      className={[
        'uno-card',
        `color-${card.color.toLowerCase()}`,
        selected ? 'is-selected' : '',
        playable ? 'is-playable' : '',
        dimmed ? 'is-dimmed' : '',
        dragging ? 'is-dragging' : '',
        inHand ? 'in-hand' : '',
      ]
        .filter(Boolean)
        .join(' ')}
      onClick={onClick}
      onPointerDown={onPointerDown}
      onContextMenu={onContextMenu}
      disabled={!interactive}
      aria-pressed={selected}
      title={`${colorMeta.label} — ${display.title}`}
    >
      <div className="uno-card-inner">
        <span className="uno-corner top-left">{display.symbol}</span>
        <div className="uno-oval">
          <span className="uno-center-symbol">{display.symbol}</span>
        </div>
        <span className="uno-corner bottom-right">{display.symbol}</span>
      </div>
    </button>
  );
}
