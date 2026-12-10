import type { MouseEventHandler, PointerEventHandler } from 'react';
import {
  BANG_CARD_META,
  BANG_SUIT_META,
  formatBangRank,
  type BangCard,
} from '../types/bang';

interface BangCardViewProps {
  card: BangCard;
  selected?: boolean;
  dragging?: boolean;
  disabled?: boolean;
  inHand?: boolean;
  cardRef?: (el: HTMLButtonElement | null) => void;
  onClick?: () => void;
  onPointerDown?: PointerEventHandler<HTMLButtonElement>;
  onContextMenu?: MouseEventHandler<HTMLButtonElement>;
}

export function BangCardView({
  card,
  selected = false,
  dragging = false,
  disabled = false,
  inHand = false,
  cardRef,
  onClick,
  onPointerDown,
  onContextMenu,
}: BangCardViewProps) {
  const meta = BANG_CARD_META[card.type];
  const suitMeta = BANG_SUIT_META[card.suit];
  const rankText = card.rankLabel ?? formatBangRank(card.rank);
  const interactive = (Boolean(onClick) || Boolean(onPointerDown)) && !disabled;

  return (
    <button
      ref={cardRef}
      type="button"
      className={[
        'bg-card',
        `border-${meta.border}`,
        selected ? 'is-selected' : '',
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
      title={`${meta.title} (${rankText}${suitMeta.symbol}): ${meta.desc}`}
    >
      <div className="bg-card-frame">
        <div className="bg-card-top">
          <div className={`bg-suit-badge${suitMeta.isRed ? ' is-red' : ''}`}>
            <span>{rankText}</span>
            <span>{suitMeta.symbol}</span>
          </div>
          <span className="bg-card-title">{meta.title}</span>
        </div>

        <div className="bg-card-center">
          <span className="bg-card-icon" aria-hidden="true">
            {meta.icon}
          </span>
          <span className="bg-card-desc">{meta.desc}</span>
        </div>

        <div className="bg-card-tag-row">
          <span className="bg-card-tag">{meta.tag}</span>
          <span className={`bg-card-type-pill ${meta.border}`}>
            {meta.border === 'blue' ? 'Trang bị' : 'Dùng ngay'}
          </span>
        </div>
      </div>
    </button>
  );
}
