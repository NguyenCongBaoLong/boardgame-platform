import type { PointerEventHandler } from 'react';
import { CARD_META, type Card } from '../types/game';
import { CardArtwork } from './CardArtwork';

interface CardViewProps {
  card: Card;
  selected?: boolean;
  dragging?: boolean;
  disabled?: boolean;
  compact?: boolean;
  inHand?: boolean;
  cardRef?: (el: HTMLButtonElement | null) => void;
  onClick?: () => void;
  onPointerDown?: PointerEventHandler<HTMLButtonElement>;
  onPointerMove?: PointerEventHandler<HTMLButtonElement>;
  onPointerUp?: PointerEventHandler<HTMLButtonElement>;
  onPointerCancel?: PointerEventHandler<HTMLButtonElement>;
}

export function CardView({
  card,
  selected = false,
  dragging = false,
  disabled = false,
  compact = false,
  inHand = false,
  cardRef,
  onClick,
  onPointerDown,
  onPointerMove,
  onPointerUp,
  onPointerCancel,
}: CardViewProps) {
  const meta = CARD_META[card.type];
  const interactive = (Boolean(onClick) || Boolean(onPointerDown)) && !disabled;

  return (
    <button
      ref={cardRef}
      type="button"
      className={[
        'ek-card',
        `theme-${meta.theme}`,
        selected ? 'is-selected' : '',
        dragging ? 'is-dragging' : '',
        compact ? 'is-compact' : '',
        inHand ? 'in-hand' : '',
      ]
        .filter(Boolean)
        .join(' ')}
      onClick={onClick}
      onPointerDown={onPointerDown}
      onPointerMove={onPointerMove}
      onPointerUp={onPointerUp}
      onPointerCancel={onPointerCancel}
      disabled={!interactive}
      aria-pressed={selected}
      title={`${meta.title}: ${meta.shortDesc}`}
    >
      <div className="ek-card-inner">
        <div className="ek-card-corner">
          <span className="ek-corner-icon" aria-hidden="true">
            {meta.cornerIcon}
          </span>
          <span className="ek-corner-tag">{meta.cornerTag}</span>
        </div>

        {meta.isCatCard && (
          <span className="ek-cat-combo-badge" aria-label="Combo 2 lá">
            🐾×2
          </span>
        )}

        <div className="ek-card-art">
          <CardArtwork type={card.type} />
        </div>

        <div className="ek-card-banner">{meta.title}</div>
      </div>
    </button>
  );
}
