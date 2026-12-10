import type { MouseEventHandler, PointerEventHandler } from 'react';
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
  onContextMenu?: MouseEventHandler<HTMLButtonElement>;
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
  onContextMenu,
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
      onContextMenu={onContextMenu}
      disabled={!interactive}
      aria-pressed={selected}
      title={`${meta.title} (${meta.subtitle}): ${meta.shortDesc}`}
    >
      {/* Authentic Exploding Kittens Card Frame: white paper stock + colored inner border */}
      <div className="ek-card-frame">
        {/* Top Header: corner icon + condensed title & subtitle */}
        <div className="ek-card-header">
          <div className="ek-card-corner-badge">
            <span className="ek-corner-icon" aria-hidden="true">
              {meta.cornerIcon}
            </span>
            <span className="ek-corner-tag">{meta.cornerTag}</span>
          </div>
          <div className="ek-card-titles">
            <span className="ek-card-title">{meta.title}</span>
            {!compact && <span className="ek-card-subtitle">{meta.subtitle}</span>}
          </div>
        </div>

        {/* Center Hand-Painted Colored Blob with Artwork + { Rule Text } */}
        <div className="ek-card-blob">
          <div className="ek-card-art">
            <CardArtwork type={card.type} />
          </div>
          {!compact && (
            <div className="ek-card-rule">
              <span className="ek-brace">{'{'}</span>
              <span className="ek-rule-text">{meta.shortDesc}</span>
              <span className="ek-brace">{'}'}</span>
            </div>
          )}
        </div>

        {/* Bottom Inverted Playing-Card Footer */}
        {!compact && (
          <div className="ek-card-footer" aria-hidden="true">
            <span className="ek-pack-tag">MVP</span>
            <div className="ek-footer-inverted">
              <span className="ek-footer-title">{meta.title}</span>
              <span className="ek-footer-icon">{meta.cornerIcon}</span>
            </div>
          </div>
        )}
      </div>
    </button>
  );
}
