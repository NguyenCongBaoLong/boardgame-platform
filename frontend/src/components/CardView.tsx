import { CARD_META, type Card } from '../types/game';
import { CardArtwork } from './CardArtwork';

interface CardViewProps {
  card: Card;
  selected?: boolean;
  disabled?: boolean;
  compact?: boolean;
  inHand?: boolean;
  onClick?: () => void;
}

export function CardView({
  card,
  selected = false,
  disabled = false,
  compact = false,
  inHand = false,
  onClick,
}: CardViewProps) {
  const meta = CARD_META[card.type];
  const interactive = Boolean(onClick) && !disabled;

  return (
    <button
      type="button"
      className={[
        'ek-card',
        `theme-${meta.theme}`,
        selected ? 'is-selected' : '',
        compact ? 'is-compact' : '',
        inHand ? 'in-hand' : '',
      ]
        .filter(Boolean)
        .join(' ')}
      onClick={onClick}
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
