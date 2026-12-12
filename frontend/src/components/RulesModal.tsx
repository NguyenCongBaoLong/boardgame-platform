import { useState } from 'react';
import type { GameKind } from '../services/roomApi';

interface RulesModalProps {
  initialGame: GameKind;
  onClose: () => void;
}

type EkTab = 'basics' | 'cards' | 'controls';
type BangTab = 'roles' | 'turn' | 'cards' | 'characters';
type UnoTab = 'basics' | 'cards';
type NinjaTab = 'basics' | 'cards';

export function RulesModal({ initialGame, onClose }: RulesModalProps) {
  const [game, setGame] = useState<GameKind>(initialGame);
  const [ekTab, setEkTab] = useState<EkTab>('basics');
  const [bangTab, setBangTab] = useState<BangTab>('roles');
  const [unoTab, setUnoTab] = useState<UnoTab>('basics');
  const [ninjaTab, setNinjaTab] = useState<NinjaTab>('basics');

  return (
    <div className="ek-modal-backdrop" onClick={onClose}>
      <div
        className="ek-modal-box rules-modal-box"
        role="dialog"
        aria-modal="true"
        aria-label="Hướng dẫn luật chơi"
        onClick={(e) => e.stopPropagation()}
      >
        <header className="ek-modal-header">
          <h2>📖 Hướng dẫn luật chơi</h2>
          <button type="button" className="ek-pass-btn" onClick={onClose}>
            Đóng
          </button>
        </header>

        {/* Game Switcher */}
        <div className="rules-game-switch rules-four-cols" role="tablist">
          <button
            type="button"
            role="tab"
            aria-selected={game === 'exploding-kittens'}
            className={`rules-game-btn${game === 'exploding-kittens' ? ' is-active' : ''}`}
            onClick={() => setGame('exploding-kittens')}
          >
            💣 Mèo Nổ
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={game === 'bang'}
            className={`rules-game-btn${game === 'bang' ? ' is-active' : ''}`}
            onClick={() => setGame('bang')}
          >
            🤠 BANG!
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={game === 'uno'}
            className={`rules-game-btn${game === 'uno' ? ' is-active' : ''}`}
            onClick={() => setGame('uno')}
          >
            🎨 UNO!
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={game === 'ninja'}
            className={`rules-game-btn${game === 'ninja' ? ' is-active' : ''}`}
            onClick={() => setGame('ninja')}
          >
            🥷 Ninja
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={game === 'nana'}
            className={`rules-game-btn${game === 'nana' ? ' is-active' : ''}`}
            onClick={() => setGame('nana')}
          >
            🍀 Nana
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={game === 'avalon'}
            className={`rules-game-btn${game === 'avalon' ? ' is-active' : ''}`}
            onClick={() => setGame('avalon')}
          >
            🏰 Avalon
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={game === 'splendor'}
            className={`rules-game-btn${game === 'splendor' ? ' is-active' : ''}`}
            onClick={() => setGame('splendor')}
          >
            💎 Splendor
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={game === 'skull'}
            className={`rules-game-btn${game === 'skull' ? ' is-active' : ''}`}
            onClick={() => setGame('skull')}
          >
            💀 Skull
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={game === 'side-effects'}
            className={`rules-game-btn${game === 'side-effects' ? ' is-active' : ''}`}
            onClick={() => setGame('side-effects')}
          >
            💊 Side Effects
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={game === 'catan'}
            className={`rules-game-btn${game === 'catan' ? ' is-active' : ''}`}
            onClick={() => setGame('catan')}
          >
            🏝️ Catan
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={game === 'raptor'}
            className={`rules-game-btn${game === 'raptor' ? ' is-active' : ''}`}
            onClick={() => setGame('raptor')}
          >
            🦖 Raptor
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={game === 'seven-ronin'}
            className={`rules-game-btn${game === 'seven-ronin' ? ' is-active' : ''}`}
            onClick={() => setGame('seven-ronin')}
          >
            ⚔️ 7 Ronin
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={game === 'mr-jack'}
            className={`rules-game-btn${game === 'mr-jack' ? ' is-active' : ''}`}
            onClick={() => setGame('mr-jack')}
          >
            🕵️ Mr. Jack NY
          </button>
          {/* Temporarily hidden until Werewolf is finalized */}
        </div>

        {/* Sub-tabs */}
        {game === 'exploding-kittens' ? (
          <div className="rules-subtabs">
            <button
              type="button"
              className={`rules-subtab${ekTab === 'basics' ? ' is-active' : ''}`}
              onClick={() => setEkTab('basics')}
            >
              Cách chơi nhanh
            </button>
            <button
              type="button"
              className={`rules-subtab${ekTab === 'cards' ? ' is-active' : ''}`}
              onClick={() => setEkTab('cards')}
            >
              Lá bài & Combo
            </button>
            <button
              type="button"
              className={`rules-subtab${ekTab === 'controls' ? ' is-active' : ''}`}
              onClick={() => setEkTab('controls')}
            >
              Mẹo thao tác
            </button>
          </div>
        ) : game === 'bang' ? (
          <div className="rules-subtabs">
            <button
              type="button"
              className={`rules-subtab${bangTab === 'roles' ? ' is-active' : ''}`}
              onClick={() => setBangTab('roles')}
            >
              Vai trò & Thắng
            </button>
            <button
              type="button"
              className={`rules-subtab${bangTab === 'turn' ? ' is-active' : ''}`}
              onClick={() => setBangTab('turn')}
            >
              Lượt & Tầm bắn
            </button>
            <button
              type="button"
              className={`rules-subtab${bangTab === 'cards' ? ' is-active' : ''}`}
              onClick={() => setBangTab('cards')}
            >
              Các lá bài
            </button>
            <button
              type="button"
              className={`rules-subtab${bangTab === 'characters' ? ' is-active' : ''}`}
              onClick={() => setBangTab('characters')}
            >
              Nhân vật
            </button>
          </div>
        ) : game === 'uno' ? (
          <div className="rules-subtabs">
            <button
              type="button"
              className={`rules-subtab${unoTab === 'basics' ? ' is-active' : ''}`}
              onClick={() => setUnoTab('basics')}
            >
              Cách chơi & Luật UNO!
            </button>
            <button
              type="button"
              className={`rules-subtab${unoTab === 'cards' ? ' is-active' : ''}`}
              onClick={() => setUnoTab('cards')}
            >
              Lá bài đặc biệt
            </button>
          </div>
        ) : game === 'ninja' ? (
          <div className="rules-subtabs">
            <button
              type="button"
              className={`rules-subtab${ninjaTab === 'basics' ? ' is-active' : ''}`}
              onClick={() => setNinjaTab('basics')}
            >
              Gia tộc & Tính điểm
            </button>
            <button
              type="button"
              className={`rules-subtab${ninjaTab === 'cards' ? ' is-active' : ''}`}
              onClick={() => setNinjaTab('cards')}
            >
              5 Pha Đêm & Lá đặc biệt
            </button>
          </div>
        ) : null}

        {/* Scrollable Rules Content */}
        <div className="rules-body">
          {game === 'exploding-kittens' && ekTab === 'basics' && (
            <div className="rules-section">
              <h3>🎯 Mục tiêu</h3>
              <p>
                Tránh rút trúng <strong>Mèo Nổ (Exploding Kitten)</strong> khi không có{' '}
                <strong>Defuse</strong>. Người cuối cùng còn sống sót sẽ chiến thắng!
              </p>

              <h3>🔄 Trình tự 1 lượt chơi</h3>
              <ol>
                <li>
                  Mỗi người khởi đầu với <strong>1 lá Defuse + 7 lá ngẫu nhiên</strong>. Trong bộ
                  bài rút có <strong>(số người chơi − 1)</strong> lá Mèo Nổ.
                </li>
                <li>
                  Trong lượt của mình, bạn có thể <strong>đánh bao nhiêu lá hoặc Combo tùy thích</strong>{' '}
                  (hoặc không đánh lá nào).
                </li>
                <li>
                  <strong>Rút 1 lá bài</strong> từ bộ bài rút để kết thúc lượt (trừ khi bạn dùng{' '}
                  <em>Skip</em> hoặc <em>Attack</em>).
                </li>
              </ol>

              <h3>💣 Mèo Nổ & Defuse</h3>
              <ul>
                <li>
                  Nếu rút trúng <strong>Mèo Nổ</strong> mà <strong>có Defuse</strong>: tự động tiêu
                  tốn 1 Defuse và bạn được chọn bí mật vị trí đặt lại Mèo Nổ vào bộ bài rút (từ trên
                  cùng <code>0</code> đến dưới cùng).
                </li>
                <li>
                  Nếu <strong>không có Defuse</strong>: bạn bị nổ và bị loại ngay lập tức!
                </li>
              </ul>

              <h3>🚫 Cửa sổ Nope! (5 giây)</h3>
              <ul>
                <li>
                  Mỗi khi có người đánh lá hành động hoặc Combo, đối thủ còn sống có{' '}
                  <strong>5 giây</strong> để đánh <strong>Nope!</strong> (hoặc bấm <em>Bỏ qua</em>).
                </li>
                <li>
                  Có thể chồng nhiều <strong>Nope!</strong> lên nhau: số lá Nope <strong>lẻ</strong>{' '}
                  = hành động bị <strong>HỦY</strong>; số lá Nope <strong>chẵn</strong> ={' '}
                  <strong>YUP!</strong> hành động được khôi phục.
                </li>
                <li>
                  <em>Lưu ý:</em> Không thể Nope Mèo Nổ hoặc Defuse.
                </li>
              </ul>
            </div>
          )}

          {game === 'exploding-kittens' && ekTab === 'cards' && (
            <div className="rules-section">
              <h3>🃏 Các lá bài chức năng</h3>
              <ul className="rules-list-cards">
                <li>
                  <strong>✂️ DEFUSE:</strong> Gỡ Mèo Nổ và đặt bí mật lại vào bộ bài.
                </li>
                <li>
                  <strong>🚫 NOPE:</strong> Hủy bất kỳ lá hành động hoặc Combo nào vừa đánh.
                </li>
                <li>
                  <strong>⏭️ SKIP:</strong> Kết thúc ngay 1 lượt mà không cần rút bài.
                </li>
                <li>
                  <strong>⚔️ ATTACK (2X):</strong> Kết thúc lượt không cần rút và ép người kế tiếp
                  phải đi <strong>2 lượt</strong> (đánh chồng Attack sẽ cộng dồn +2 lượt!).
                </li>
                <li>
                  <strong>🔀 SHUFFLE:</strong> Xào ngẫu nhiên lại toàn bộ bộ bài rút.
                </li>
                <li>
                  <strong>🧙 SEE THE FUTURE (3X):</strong> Xem bí mật 3 lá trên cùng của bộ bài rút
                  (chỉ một mình bạn nhìn thấy).
                </li>
                <li>
                  <strong>🙏 FAVOR:</strong> Chọn 1 đối thủ; đối thủ đó phải tự chọn 1 lá trên tay
                  đưa cho bạn.
                </li>
              </ul>

              <h3>✨ 3 Special Combos (đánh nhiều lá cùng lúc)</h3>
              <ul className="rules-list-cards">
                <li>
                  <strong>Combo 2 lá giống nhau:</strong> Chọn 1 đối thủ và <strong>cướp ngẫu nhiên 1 lá</strong>{' '}
                  từ tay họ.
                </li>
                <li>
                  <strong>Combo 3 lá giống nhau:</strong> Chọn 1 đối thủ và <strong>gọi tên 1 loại bài cụ thể</strong>{' '}
                  (VD: Defuse, Nope...). Nếu họ có thì bắt buộc đưa bạn; không có thì đoán hụt!
                </li>
                <li>
                  <strong>Combo 5 lá khác loại hoàn toàn:</strong> Chọn lấy <strong>1 lá bất kỳ từ chồng bài bỏ</strong>{' '}
                  (trừ Mèo Nổ và 5 lá vừa đánh).
                </li>
              </ul>

              <h3>📦 Bản mở rộng: Imploding Kittens</h3>
              <ul className="rules-list-cards">
                <li>
                  <strong>☢️ IMPLODING KITTEN:</strong> Rút lần 1 sẽ lật ngửa đặt lại vào bộ bài. Ai rút trúng lần 2 sẽ <strong>NỔ NGAY — không thể dùng Defuse!</strong>
                </li>
                <li>
                  <strong>🔄 REVERSE:</strong> Đảo chiều vòng chơi và kết thúc 1 lượt rút không cần rút bài.
                </li>
                <li>
                  <strong>⬇️ DRAW FROM THE BOTTOM:</strong> Kết thúc lượt bằng cách rút lá <strong>dưới cùng</strong> của bộ bài.
                </li>
                <li>
                  <strong>🐾 FERAL CAT:</strong> Lá Mèo hoang (Wild) có thể ghép cặp/bộ 3 với bất kỳ lá Mèo nào.
                </li>
              </ul>

              <h3>📦 Bản mở rộng: Streaking Kittens</h3>
              <ul className="rules-list-cards">
                <li>
                  <strong>🛡️ STREAKING KITTEN:</strong> Khi cầm lá này trên tay, bạn có thể <strong>giữ bí mật 1 lá Mèo Nổ trên tay mà không bị nổ!</strong> (Nếu mất Streaking Kitten mà vẫn cầm Mèo Nổ thì sẽ nổ ngay.)
                </li>
                <li>
                  <strong>⚡ SUPER SKIP:</strong> Bỏ qua <strong>toàn bộ</strong> số lượt rút còn lại (dù bị chồng nhiều Attack).
                </li>
                <li>
                  <strong>↕️ SWAP TOP &amp; BOTTOM:</strong> Hoán đổi vị trí lá trên cùng và lá dưới cùng bộ bài rút.
                </li>
                <li>
                  <strong>🔮 SEE THE FUTURE (5X):</strong> Xem bí mật tới <strong>5 lá trên cùng</strong> bộ bài rút.
                </li>
              </ul>
            </div>
          )}

          {game === 'exploding-kittens' && ekTab === 'controls' && (
            <div className="rules-section">
              <h3>📱 Mẹo thao tác nhanh (Điện thoại & PC)</h3>
              <ul>
                <li>
                  <strong>Chạm 1 lần vào lá bài:</strong> Nhấc bài lên để chọn (có thể chạm chọn tối
                  đa 5 lá để ghép Combo 2, 3, 5).
                </li>
                <li>
                  <strong>Chạm đúp (2 lần nhanh):</strong> Phóng to lá bài rõ nét giữa màn hình để
                  đọc kỹ chi tiết.
                </li>
                <li>
                  <strong>Nhấn giữ (~0.2 giây) rồi kéo trái/phải:</strong> Sắp xếp lại thứ tự các lá
                  bài trên tay theo ý muốn (dùng được cả khi chưa tới lượt).
                </li>
                <li>
                  <strong>Chạm vào chồng bài bỏ:</strong> Phóng to xem rõ lá bài đối thủ vừa đánh.
                </li>
              </ul>
            </div>
          )}

          {game === 'bang' && bangTab === 'roles' && (
            <div className="rules-section">
              <h3>🎭 Vai trò bí mật & Cách thắng (4–7 người)</h3>
              <ul className="rules-list-cards">
                <li>
                  <strong>⭐ Cảnh sát trưởng (Sheriff):</strong> Công khai ngay từ đầu, đi đầu tiên
                  và được <strong>+1 HP tối đa</strong>. Thắng khi tiêu diệt hết <em>Outlaw</em> &{' '}
                  <em>Renegade</em>.
                </li>
                <li>
                  <strong>🛡️ Phó cảnh sát (Deputy):</strong> Ẩn vai trò, bảo vệ Sheriff và thắng
                  cùng Sheriff.
                </li>
                <li>
                  <strong>🤠 Tướng cướp (Outlaw):</strong> Ẩn vai trò. Thắng ngay khi{' '}
                  <strong>Sheriff bị hạ gục</strong> (trừ trường hợp duy nhất còn sống là Renegade).
                </li>
                <li>
                  <strong>🐺 Kẻ phản bội (Renegade):</strong> Ẩn vai trò. Chỉ thắng khi là{' '}
                  <strong>người sống sót duy nhất cuối cùng</strong> (tức phải hạ Outlaw/Deputy trước
                  rồi mới đấu tay đôi hạ Sheriff sau cùng!).
                </li>
              </ul>

              <h3>📊 Phân bổ vai trò chuẩn</h3>
              <ul>
                <li><strong>4 người:</strong> 1 Sheriff · 1 Renegade · 2 Outlaws</li>
                <li><strong>5 người:</strong> 1 Sheriff · 1 Renegade · 2 Outlaws · 1 Deputy</li>
                <li><strong>6 người:</strong> 1 Sheriff · 1 Renegade · 3 Outlaws · 1 Deputy</li>
                <li><strong>7 người:</strong> 1 Sheriff · 1 Renegade · 3 Outlaws · 2 Deputies</li>
              </ul>

              <h3>💰 Thưởng & Phạt khi hạ gục</h3>
              <ul>
                <li>Hạ gục 1 <strong>Outlaw</strong> → người kết liễu được <strong>rút thưởng 3 lá bài</strong>.</li>
                <li>
                  <strong>Sheriff</strong> bắn nhầm <strong>Deputy</strong> → Sheriff phải{' '}
                  <strong>bỏ toàn bộ bài trên tay và trang bị</strong>!
                </li>
              </ul>
            </div>
          )}

          {game === 'bang' && bangTab === 'turn' && (
            <div className="rules-section">
              <h3>🔄 3 Bước trong 1 lượt chơi</h3>
              <ol>
                <li>
                  <strong>Đầu lượt (tự động):</strong> Kiểm tra <em>Dynamite</em> (nổ nếu rút ra{' '}
                  <strong>2–9 ♠</strong> gây −3 HP, không thì chuyền vòng) → kiểm tra <em>Jail</em>{' '}
                  (rút ra <strong>♥</strong> thì thoát ngục, không thì mất lượt) → tự động{' '}
                  <strong>rút 2 lá bài</strong>.
                </li>
                <li>
                  <strong>Đánh bài:</strong> Đánh bao nhiêu lá tùy thích, nhưng mặc định chỉ được
                  bắn tối đa <strong>1 lá BANG!/lượt</strong> (trừ khi cầm súng <em>Volcanic</em>{' '}
                  hoặc là nhân vật <em>Willy the Kid</em>).
                </li>
                <li>
                  <strong>Kết thúc lượt:</strong> Bấm <em>Hết lượt</em>. Nếu số lá trên tay lớn hơn
                  HP hiện tại, bạn phải bỏ bớt bài cho bằng số HP.
                </li>
              </ol>

              <h3>📏 Khoảng cách & Tầm bắn</h3>
              <ul>
                <li>
                  Khoảng cách cơ bản = số ghế ngắn nhất giữa 2 người còn sống (hệ thống tự tính và
                  hiện sẵn <strong>📏</strong> trên từng đối thủ!).
                </li>
                <li>
                  <strong>🐴 Mustang:</strong> Người khác nhìn bạn <strong>+1 khoảng cách</strong>.
                </li>
                <li>
                  <strong>🔭 Scope:</strong> Bạn nhìn mọi người khác <strong>−1 khoảng cách</strong>{' '}
                  (tối thiểu là 1).
                </li>
                <li>
                  <strong>🔫 Tầm súng:</strong> Mặc định <em>Colt .45</em> (1), <em>Volcanic</em>{' '}
                  (1, bắn vô hạn), <em>Schofield</em> (2), <em>Remington</em> (3),{' '}
                  <em>Rev. Carabine</em> (4), <em>Winchester</em> (5).
                </li>
              </ul>
            </div>
          )}

          {game === 'bang' && bangTab === 'cards' && (
            <div className="rules-section">
              <h3>🟫 Bài Nâu (Dùng ngay)</h3>
              <ul className="rules-list-cards">
                <li><strong>🔫 BANG!:</strong> Bắn 1 mục tiêu trong tầm súng (mục tiêu cần <em>Missed!</em> hoặc <em>Barrel</em> để né).</li>
                <li><strong>💨 MISSED!:</strong> Né 1 phát đạn <em>BANG!</em> hoặc <em>Gatling</em>.</li>
                <li><strong>🍺 BEER:</strong> Hồi +1 HP (tự động cứu sống khi về 0 HP; vô hiệu khi chỉ còn 2 người sống).</li>
                <li><strong>🍻 SALOON:</strong> Tất cả người chơi còn sống hồi +1 HP.</li>
                <li><strong>🐎 STAGECOACH / 💰 WELLS FARGO:</strong> Rút ngay 2 lá / 3 lá bài.</li>
                <li><strong>🖐️ PANIC!:</strong> Cướp 1 lá trên tay hoặc trang bị của đối thủ ở <strong>khoảng cách 1</strong>.</li>
                <li><strong>💥 CAT BALOU:</strong> Ép bỏ 1 lá trên tay hoặc trang bị của <strong>bất kỳ</strong> đối thủ nào.</li>
                <li><strong>🔥 GATLING:</strong> Bắn toàn bộ người chơi khác (không tính vào giới hạn 1 BANG!/lượt).</li>
                <li><strong>🏹 INDIANS!:</strong> Mọi người chơi khác phải bỏ 1 lá <em>BANG!</em> hoặc mất 1 HP.</li>
                <li><strong>⚔️ DUEL:</strong> Thách đấu 1 mục tiêu, hai bên luân phiên bỏ <em>BANG!</em>; ai hết trước mất 1 HP.</li>
                <li><strong>🏪 GENERAL STORE:</strong> Lật số lá bằng số người sống, lần lượt chọn vòng tròn.</li>
              </ul>

              <h3>🟦 Bài Xanh (Trang bị đặt trước mặt)</h3>
              <ul className="rules-list-cards">
                <li><strong>🛢️ BARREL:</strong> Khi bị bắn, bấm rút kiểm tra — nếu ra chất <strong>♥</strong> thì né được 1 phát đạn!</li>
                <li><strong>⛓️ JAIL:</strong> Đặt lên đối thủ (trừ Sheriff) để khóa lượt nếu đầu lượt họ không rút ra chất <strong>♥</strong>.</li>
                <li><strong>🧨 DYNAMITE:</strong> Chuyền vòng mỗi đầu lượt; ai rút trúng <strong>2–9 ♠</strong> sẽ nổ <strong>−3 HP</strong>!</li>
                <li><strong>🔫 5 loại Súng · 🐴 Mustang · 🔭 Scope:</strong> Tăng tầm bắn và thay đổi khoảng cách.</li>
              </ul>

              <h3>📦 Bản mở rộng: Dodge City (7 lá bài mới)</h3>
              <ul className="rules-list-cards">
                <li><strong>🤸 DODGE:</strong> Dùng như <em>Missed!</em> để né đạn và <strong>rút thêm 1 lá bài</strong>.</li>
                <li><strong>👊 PUNCH:</strong> Tấn công mục tiêu ở <strong>khoảng cách 1</strong> (cần Missed! để né, không tính giới hạn 1 BANG!/lượt).</li>
                <li><strong>🎯 SPRINGFIELD:</strong> Bắn bất kỳ đối thủ nào <strong>không kể khoảng cách</strong> (cần Missed! để né).</li>
                <li><strong>🥃 TEQUILA:</strong> Hồi <strong>+1 HP</strong> cho bản thân hoặc đồng đội.</li>
                <li><strong>🍾 WHISKY:</strong> Hồi ngay <strong>+2 HP</strong> cho bản thân.</li>
                <li><strong>💢 BRAWL:</strong> Ép <strong>mọi đối thủ khác</strong> bỏ ngẫu nhiên 1 lá bài hoặc trang bị.</li>
                <li><strong>🐴 PONY EXPRESS:</strong> Rút ngay <strong>3 lá bài</strong>.</li>
              </ul>
            </div>
          )}

          {game === 'bang' && bangTab === 'characters' && (
            <div className="rules-section">
              <p>
                🎯 <strong>Chọn nhân vật đầu ván:</strong> Khi ván bắt đầu, mỗi người biết vai trò bí mật của mình và được phát ngẫu nhiên <strong>2 nhân vật</strong> để tự chọn <strong>1 nhân vật</strong> sử dụng!
              </p>

              <h3>🤠 16 Nhân vật Bản gốc (Core)</h3>
              <ul className="rules-list-cards">
                <li><strong>Willy the Kid (4 HP):</strong> Bắn <strong>không giới hạn</strong> số lá BANG! trong lượt.</li>
                <li><strong>Calamity Janet (4 HP):</strong> Dùng lá <strong>BANG! thay cho Missed!</strong> và ngược lại.</li>
                <li><strong>Paul Regret (3 HP):</strong> Người khác luôn nhìn bạn ở khoảng cách <strong>+1</strong> (cộng dồn Mustang).</li>
                <li><strong>Rose Doolan (4 HP):</strong> Bạn luôn nhìn mọi người ở khoảng cách <strong>−1</strong> (cộng dồn Scope).</li>
                <li><strong>Bart Cassidy (4 HP):</strong> Mỗi khi mất 1 HP, lập tức <strong>rút 1 lá bài</strong>.</li>
                <li><strong>El Gringo (3 HP):</strong> Mỗi khi bị người khác làm mất 1 HP, <strong>cướp ngẫu nhiên 1 lá</strong> từ tay họ.</li>
                <li><strong>Suzy Lafayette (4 HP):</strong> Ngay khi <strong>hết bài trên tay</strong>, lập tức rút 1 lá mới.</li>
                <li><strong>Slab the Killer (4 HP):</strong> Đối thủ cần tới <strong>2 lá Missed!</strong> (hoặc Barrel + Missed!) để né BANG! của bạn.</li>
                <li><strong>Black Jack (4 HP):</strong> Đầu lượt rút lá thứ 2 ra chất <strong>♥/♦</strong> được rút thêm <strong>lá thứ 3</strong>!</li>
                <li><strong>Jourdonnais (4 HP):</strong> Luôn có kỹ năng <strong>Barrel bẩm sinh</strong> (rút kiểm tra ♥ để né đạn khi bị bắn).</li>
                <li><strong>Lucky Duke (4 HP):</strong> Rút kiểm tra (<em>Barrel, Jail, Dynamite</em>) lật <strong>2 lá</strong> và chọn kết quả có lợi nhất!</li>
                <li><strong>Vulture Sam (4 HP):</strong> Mỗi khi có ai bị loại, thu <strong>toàn bộ bài trên tay &amp; trang bị</strong> của họ!</li>
                <li><strong>Jesse Jones (4 HP):</strong> Đầu lượt rút lá đầu tiên ngẫu nhiên từ tay đối thủ nhiều bài nhất.</li>
                <li><strong>Pedro Ramirez (4 HP):</strong> Đầu lượt tự động lấy lá trên cùng <strong>chồng bài bỏ</strong> thay cho lá rút đầu tiên.</li>
                <li><strong>Kit Carlson (4 HP):</strong> Đầu lượt xem <strong>3 lá trên cùng</strong>, giữ 2 lá mạnh nhất và đặt 1 lá lại lên đỉnh bộ bài.</li>
                <li><strong>Sid Ketchum (4 HP):</strong> Khi về 0 HP (không có Beer) mà còn ≥ 2 lá, tự động <strong>bỏ 2 lá tự cứu +1 HP</strong>!</li>
              </ul>

              <h3>📦 7 Nhân vật Bản mở rộng (Dodge City)</h3>
              <ul className="rules-list-cards">
                <li><strong>Apache Kid (3 HP):</strong> Miễn nhiễm hoàn toàn với mọi lá bài mang chất <strong>♦ (Rô)</strong> từ đối thủ.</li>
                <li><strong>Bill Noface (4 HP):</strong> Đầu lượt rút <strong>1 + số HP đã mất</strong> lá bài.</li>
                <li><strong>Elena Fuente (3 HP):</strong> Có thể dùng <strong>bất kỳ lá bài nào</strong> trên tay như <em>Missed!</em> để né đạn.</li>
                <li><strong>Molly Stark (4 HP):</strong> Mỗi khi đánh bài phòng thủ ngoài lượt, lập tức <strong>rút 1 lá bài</strong>.</li>
                <li><strong>Pixie Pete (3 HP):</strong> Đầu lượt rút <strong>3 lá bài</strong> thay vì 2 lá!</li>
                <li><strong>Tequila Joe (4 HP):</strong> Mỗi lá <strong>Beer</strong> sử dụng hồi tới <strong>+2 HP</strong> thay vì +1 HP!</li>
                <li><strong>Sean Mallory (3 HP):</strong> Cuối lượt được giữ tối đa <strong>10 lá bài</strong> trên tay (không bị giới hạn theo HP).</li>
              </ul>
            </div>
          )}

          {game === 'uno' && unoTab === 'basics' && (
            <div className="rules-section">
              <h3>🎯 Mục tiêu (2–8 người chơi)</h3>
              <p>
                Mỗi người được chia <strong>7 lá bài</strong>. Ai đánh hết toàn bộ bài trên tay đầu
                tiên (0 lá) sẽ chiến thắng!
              </p>

              <h3>🔄 Cách đánh trong lượt</h3>
              <ol>
                <li>
                  Đánh 1 lá bài <strong>cùng màu</strong>, <strong>cùng số/ký hiệu</strong> với lá
                  trên cùng chồng bài bỏ, hoặc đánh lá <strong>Đổi màu (Wild / +4)</strong>.
                </li>
                <li>
                  Nếu không có lá đánh được, chạm bộ bài để <strong>rút 1 lá</strong>. Nếu lá vừa
                  rút đánh được ngay, bạn có thể đánh luôn hoặc bấm <em>Bỏ qua lượt</em>.
                </li>
              </ol>

              <h3>📣 Luật hô UNO! & Bắt lỗi (+2)</h3>
              <ul>
                <li>
                  Khi còn <strong>1 hoặc 2 lá</strong> trên tay, nhớ bấm nút <strong>📣 UNO!</strong>.
                </li>
                <li>
                  Nếu bạn chỉ còn 1 lá mà <strong>quên bấm UNO!</strong>, bất kỳ đối thủ nào cũng có
                  thể bấm <strong>🚨 Bắt UNO (+2)</strong> khiến bạn bị phạt rút ngay 2 lá!
                </li>
              </ul>
            </div>
          )}

          {game === 'uno' && unoTab === 'cards' && (
            <div className="rules-section">
              <h3>⚡ Các lá bài chức năng</h3>
              <ul className="rules-list-cards">
                <li><strong>⊘ Cấm lượt (Skip):</strong> Người kế tiếp bị mất lượt.</li>
                <li><strong>⇄ Đảo chiều (Reverse):</strong> Đổi chiều vòng chơi (khi chơi 2 người, Reverse có tác dụng như Skip — bạn được đi tiếp!).</li>
                <li><strong>+2 (Draw Two):</strong> Ép người kế tiếp rút 2 lá — <strong>hỗ trợ chồng +2 cộng dồn</strong> (+2 → +4 → +6...)!</li>
                <li><strong>🎨 Đổi màu (Wild):</strong> Đánh bất kỳ lúc nào và chọn 1 trong 4 màu mới.</li>
                <li><strong>+4 (Wild Draw Four):</strong> Chọn màu mới, ép người kế tiếp rút 4 lá — <strong>có thể đánh +4 đè lên +2 hoặc chồng +4 lên +4</strong>!</li>
              </ul>

              <h3>📦 Bản mở rộng: UNO No Mercy</h3>
              <ul className="rules-list-cards">
                <li><strong>🔥 Lá +6 &amp; +10:</strong> Cộng dồn mọi lá cộng có giá trị <strong>≥ mức hiện tại</strong> (<code>+2 ≤ +4 ≤ +6 ≤ +10</code>)!</li>
                <li><strong>🔄 Luật 0-7:</strong> Đánh <strong>số 0</strong> xoay chuyền toàn bộ bài trên tay cả bàn; đánh <strong>số 7</strong> đổi toàn bộ bài với đối thủ ít bài nhất!</li>
                <li><strong>💀 Mercy Rule (25 lá):</strong> Ai cầm từ <strong>25 lá bài trở lên</strong> sẽ bị <strong>LOẠI NGAY</strong>; người sống sót cuối cùng chiến thắng!</li>
              </ul>
            </div>
          )}

          {game === 'ninja' && ninjaTab === 'basics' && (
            <div className="rules-section">
              <h3>🏯 Gia tộc & Mục tiêu (4–11 người chơi)</h3>
              <ul>
                <li>
                  Mỗi vòng chia bí mật <strong>🌸 Gia tộc Sen (Lotus)</strong> đấu với{' '}
                  <strong>🦢 Gia tộc Hạc (Crane)</strong> (Rank 1–5, số càng nhỏ cấp càng cao). Số
                  người lẻ có thêm <strong>⚔️ Ronin</strong> trung lập.
                </li>
                <li>
                  <strong>Draft 2 bước:</strong> Chia 3 lá Ninja → giữ 1, chuyền 2 → giữ 1, bỏ 1
                  (mỗi người cầm 2 lá bước vào Đêm).
                </li>
                <li>
                  <strong>Bình minh & Tính điểm:</strong> Gia tộc nào có người sống sót mang{' '}
                  <strong>Rank nhỏ nhất</strong> sẽ thắng vòng — <strong>cả gia tộc</strong> (kể cả
                  người đã chết) đều nhận Token Danh dự (2–4đ). Ronin sống sót cũng nhận Token! Ai
                  đạt <strong>10 🏆</strong> đầu tiên thắng cả trận.
                </li>
              </ul>
            </div>
          )}

          {game === 'ninja' && ninjaTab === 'cards' && (
            <div className="rules-section">
              <h3>🌙 5 Pha Đêm (chạy tuần tự 1 → 5)</h3>
              <ul className="rules-list-cards">
                <li><strong>1. 🕵️ Spy:</strong> Xem bí mật Gia tộc của 1 người (lưu vào sổ tay tình báo riêng của bạn).</li>
                <li><strong>2. 🔮 Mystic:</strong> Xem bí mật Gia tộc & 1 lá bài Ninja của 1 người.</li>
                <li><strong>3. 🎭 Trickster:</strong> <em>Shapeshifter</em> tráo Gia tộc 2 người; <em>Troublemaker</em> ép 1 người lật công khai Gia tộc.</li>
                <li><strong>4. 🗡️ Blind Assassin:</strong> Ám sát mù 1 người (cẩn thận giết nhầm đồng đội!).</li>
                <li><strong>5. 🥷 Shinobi:</strong> Soi Gia tộc 1 người rồi quyết định <strong>Giết hoặc Tha</strong> ngay tại chỗ!</li>
                <li><strong>🛡️ Mirror Monk / 🩸 Martyr / 🧠 Mastermind:</strong> Tự phản đòn giết ngược sát thủ, nhận Token khi hy sinh, hoặc giúp phe thắng vòng nếu sống tới Bình minh!</li>
              </ul>
            </div>
          )}

          {game === 'nana' && (
            <div className="rules-section">
              <h3>🍀 Luật chơi Nana / Trio (3–6 người chơi)</h3>
              <p>
                Bộ bài gồm <strong>36 lá</strong> đánh số từ <strong>1 đến 12</strong> (mỗi số có
                đúng 3 lá). Bài trên tay mỗi người luôn được{' '}
                <strong>xếp tự động từ nhỏ đến lớn</strong>; các lá dư úp giữa bàn.
              </p>

              <h3>🔄 Trong lượt của bạn</h3>
              <ol>
                <li>
                  Lật lần lượt từng lá bài từ 1 trong 3 nguồn: <strong>1 ô úp giữa bàn</strong>,
                  hoặc yêu cầu bất kỳ ai (kể cả chính mình) lật lá{' '}
                  <strong>⬇️ Nhỏ nhất</strong> hoặc <strong>⬆️ Lớn nhất</strong> đang úp trên tay.
                </li>
                <li>
                  Nếu lá thứ 2 <strong>trùng số</strong> với lá thứ 1 → tiếp tục tìm lá thứ 3! Gom
                  đủ <strong>3 lá giống nhau</strong> sẽ ghi được <strong>1 bộ Trio</strong>.
                </li>
                <li>
                  Nếu lật <strong>lệch số</strong> → tất cả lá vừa lật sẽ hiện 1.8 giây cho mọi
                  người ghi nhớ rồi tự úp lại và chuyển lượt.
                </li>
              </ol>

              <h3>🏆 3 Cách chiến thắng ngay lập tức</h3>
              <ul className="rules-list-cards">
                <li><strong>🍀 Bộ 3 số 7:</strong> Gom được Trio số 7 là <strong>thắng ngay lập tức</strong>!</li>
                <li><strong>🎯 Đủ 3 bộ Trio:</strong> Gom đủ 3 bộ 3 bất kỳ.</li>
                <li><strong>✨ 2 bộ Trio kết nối thành 7:</strong> Tổng hoặc hiệu 2 bộ Trio của bạn bằng <strong>7</strong> (VD: <code>2 + 5 = 7</code>, <code>11 − 4 = 7</code>)!</li>
              </ul>
            </div>
          )}

          {game === 'avalon' && (
            <div className="rules-section">
              <h3>🏰 Luật chơi The Resistance: Avalon (5–10 người)</h3>
              <p>
                Người chơi được chia bí mật thành 2 phe: <strong>🛡️ Phe Thiện (Arthur)</strong> và{' '}
                <strong>😈 Phe Ác (Mordred)</strong>. Phe nào ghi đủ <strong>3/5 Nhiệm vụ</strong> trước sẽ tiến tới chiến thắng!
              </p>

              <h3>🔄 3 Bước trong mỗi Nhiệm vụ</h3>
              <ol>
                <li>
                  <strong>👑 Chọn đội (Team Building):</strong> Đội trưởng chọn đúng số thành viên
                  yêu cầu cho nhiệm vụ hiện tại.
                </li>
                <li>
                  <strong>🗳️ Bỏ phiếu duyệt đội (Voting):</strong> Cả bàn bí mật bỏ phiếu{' '}
                  <strong>✅ Đồng ý</strong> hoặc <strong>❌ Phản đối</strong>. Cần quá bán để đội
                  được đi. Nếu <strong>5 lần đề cử liên tiếp bị từ chối</strong> → Phe Ác thắng ngay!
                </li>
                <li>
                  <strong>⚔️ Thực hiện nhiệm vụ (Quest):</strong> Thành viên trong đội bí mật nộp
                  thẻ <strong>🏆 Thành Công</strong> (phe Thiện chỉ được nộp Thành Công) hoặc{' '}
                  <strong>💀 Phá Hoại</strong> (chỉ phe Ác mới được chọn). Chỉ cần{' '}
                  <strong>1 lá Phá Hoại</strong> là nhiệm vụ thất bại (riêng{' '}
                  <strong>Nhiệm vụ 4 từ 7+ người cần 2 lá Phá Hoại</strong>).
                </li>
              </ol>

              <h3>🧙‍♂️ Các vai trò kinh điển & Ám Sát</h3>
              <ul className="rules-list-cards">
                <li><strong>🧙‍♂️ Merlin (Thiện):</strong> Thấy toàn bộ phe Ác (trừ Mordred). Phải dẫn dắt khéo léo để không lộ thân phận!</li>
                <li><strong>🛡️ Percival (Thiện):</strong> Thấy 2 người là Merlin và Morgana nhưng không biết ai thật ai giả.</li>
                <li><strong>🗡️ Sát Thủ (Ác):</strong> Nếu phe Thiện thắng 3 nhiệm vụ, Sát Thủ được chọn 1 người phe Thiện để <strong>Ám Sát</strong> — đoán trúng <strong>Merlin</strong> thì phe Ác lật kèo thắng ngược!</li>
                <li><strong>🔮 Morgana (Ác):</strong> Giả dạng thành Merlin trong mắt Percival.</li>
                <li><strong>👑 Mordred (Ác, 7+ người):</strong> Ẩn mình khỏi tầm nhìn của Merlin.</li>
                <li><strong>🌑 Oberon (Ác, 10 người):</strong> Phe Ác đơn độc, không biết đồng đội và đồng đội cũng không biết mình.</li>
              </ul>

              <h3>📦 Bản mở rộng: Quý Bà Hồ Nước (Lady of the Lake)</h3>
              <ul className="rules-list-cards">
                <li><strong>🌊 Token Hồ Nước:</strong> Bắt đầu ở người ngồi bên phải Đội trưởng đầu tiên.</li>
                <li><strong>🔍 Soi phe bí mật:</strong> Sau khi kết thúc <strong>Nhiệm vụ 2, 3 và 4</strong>, người giữ token chọn 1 người chơi (chưa từng giữ token) để biết bí mật phe <strong>Thiện / Ác</strong> của họ, rồi chuyển token sang người đó!</li>
              </ul>
            </div>
          )}

          {game === 'splendor' && (
            <div className="rules-section">
              <h3>💎 Luật chơi Splendor (2–4 người chơi)</h3>
              <p>
                Hóa thân thành thương nhân đá quý thời Phục Hưng, tích lũy mỏ đá và mời gọi Quý tộc
                để đạt <strong>15 điểm Uy tín</strong> trước!
              </p>

              <h3>🔄 4 Hành động chọn 1 trong lượt</h3>
              <ol>
                <li><strong>Lấy 3 viên đá khác màu</strong> (trong 5 màu cơ bản).</li>
                <li><strong>Lấy 2 viên đá cùng màu</strong> (chỉ khi chồng màu đó còn <strong>≥ 4 viên</strong>).</li>
                <li><strong>Đặt cọc 1 thẻ</strong> (trên bàn hoặc úp trên đỉnh chồng bài, tối đa 3 thẻ) và nhận <strong>1 đồng 🪙 Vàng</strong> (dùng thay thế bất kỳ màu nào).</li>
                <li><strong>Mua 1 thẻ Phát triển</strong> (trên bàn hoặc trong tay đặt cọc). Mỗi thẻ đã mua giúp <strong>giảm giá vĩnh viễn 1 viên</strong> màu tương ứng cho mọi lần mua sau!</li>
              </ol>

              <h3>👑 Quy tắc đặc biệt & Chiến thắng</h3>
              <ul className="rules-list-cards">
                <li><strong>Giới hạn 10 viên đá:</strong> Cuối lượt nếu giữ quá 10 viên phải trả bớt về đúng 10.</li>
                <li><strong>Quý tộc (+3 điểm):</strong> Tự động ghé thăm cuối lượt khi bạn đủ số lượng thẻ Bonus yêu cầu (tối đa 1 Quý tộc/lượt).</li>
                <li><strong>Vòng cuối công bằng:</strong> Khi có người chạm <strong>≥ 15 điểm</strong>, chơi hết vòng đó để mọi người có cùng số lượt. Ai cao điểm nhất thắng (bằng điểm thì ai mua ít thẻ hơn thắng!).</li>
              </ul>

              <h3>📦 Bản mở rộng: Cities of Splendor (Thành phố)</h3>
              <ul className="rules-list-cards">
                <li><strong>🏛️ 3 Thành phố thay Quý tộc:</strong> Đầu ván bốc ngẫu nhiên 3 Thành phố Phục Hưng (Venice, Florence, Milan, Bruges, Seville...). Mỗi Thành phố đòi hỏi <strong>số điểm Uy tín + bộ thẻ màu đá quý</strong> nhất định.</li>
                <li><strong>🏆 Điều kiện thắng mới:</strong> Cuối lượt khi đủ điều kiện, bạn tự động chinh phục Thành phố và kích hoạt <strong>Vòng cuối cùng</strong>. Chỉ người đã chinh phục được Thành phố mới có thể giành chiến thắng!</li>
              </ul>
            </div>
          )}

          {game === 'skull' && (
            <div className="rules-section">
              <h3>💀 Luật chơi Skull (3–6 người chơi)</h3>
              <p>
                Mỗi người chơi sở hữu <strong>4 thẻ tròn</strong>: <strong>3 🌸 Hoa Hồng</strong> và{' '}
                <strong>1 💀 Đầu Lâu</strong>. Mục tiêu là thắng <strong>2 lần thử thách</strong>{' '}
                (hoặc trở thành người sống sót cuối cùng)!
              </p>

              <h3>🔄 4 Bước trong mỗi vòng</h3>
              <ol>
                <li><strong>🌹 Đặt mở màn:</strong> Tất cả người chơi cùng úp bí mật 1 thẻ xuống chồng của mình.</li>
                <li><strong>🎯 Đặt thêm hoặc Cược:</strong> Đến lượt, bạn chọn <strong>úp thêm 1 thẻ</strong> vào chồng của mình, HOẶC <strong>Cược</strong> số bông Hoa bạn tự tin lật được mà không dính Đầu Lâu!</li>
                <li><strong>🔥 Đấu giá:</strong> Khi đã có người cược, lần lượt mọi người phải <strong>Tăng mức cược</strong> hoặc <strong>Bỏ cược (Pass)</strong>. Người giữ mức cược cao nhất trở thành người thử thách.</li>
                <li><strong>⚔️ Lật thẻ:</strong> Người thử thách <strong>BẮT BUỘC phải lật hết chồng thẻ của chính mình trước</strong> (từ trên xuống), sau đó mới được chọn lật lá trên cùng của người khác.</li>
              </ol>

              <h3>🏆 Thắng / Thua thử thách</h3>
              <ul className="rules-list-cards">
                <li><strong>🌸 Lật đủ số Hoa đã cược:</strong> Ghi <strong>+1 điểm 🌹</strong>! Đủ <strong>2 điểm</strong> → <strong>THẮNG NGAY</strong>!</li>
                <li><strong>💀 Lật trúng Đầu Lâu đối thủ:</strong> Mất ngẫu nhiên <strong>1 thẻ vĩnh viễn</strong>!</li>
                <li><strong>💀 Tự lật trúng Đầu Lâu của chính mình:</strong> Bạn được tự chọn bỏ 1 thẻ (Hoa hoặc Đầu Lâu). Mất hết cả 4 thẻ sẽ bị loại khỏi ván đấu!</li>
              </ul>
            </div>
          )}

          {game === 'side-effects' && (
            <div className="rules-section">
              <h3>💊 Luật chơi Side Effects (2–8 người chơi)</h3>
              <p>
                Mỗi người chơi bắt đầu với <strong>4 Hội chứng tâm lý</strong> (3 hội chứng nếu 6–8
                người) và 4 lá bài trên tay. Ai là người đầu tiên{' '}
                <strong>chữa khỏi toàn bộ hội chứng</strong> trên bảng Tâm lý sẽ thắng ngay!
              </p>

              <h3>🔄 Trong lượt của bạn</h3>
              <ol>
                <li><strong>Rút bài:</strong> Đầu lượt hệ thống tự rút sẵn cho bạn <strong>2 lá</strong>.</li>
                <li><strong>Đánh tối đa 2 lá bài:</strong> Chọn uống Thuốc, dùng Trị Liệu, gán Tác dụng phụ lên đối thủ, đánh Biến cố, hoặc <strong>🔄 Đổi 1 lá trên tay lấy 1 lá mới từ chồng rút</strong> (tốn 1 lượt đánh).</li>
                <li><strong>🤝 Đổi bài tự do (ngoài lượt):</strong> Bất cứ lúc nào cũng có thể gửi lời mời đổi bài 1-1 với người chơi thật khác (kết hợp Mic/Chat để thương lượng!).</li>
                <li><strong>Bỏ bài dư:</strong> Cuối lượt chỉ được giữ tối đa <strong>6 lá</strong> trên tay.</li>
              </ol>

              <h3>🃏 Bộ bài chuẩn 95 lá (Kickstarter Edition)</h3>
              <ul className="rules-list-cards">
                <li><strong>☣️ 8 Rối loạn (38 lá):</strong> Sự điên loạn (4), <strong>Chứng biếng ăn (4 — KHÔNG có thuốc trị!)</strong>, Suy nghĩ tự tử (5), Rung giật (5), Yếu sinh lý (5), Nghiện cờ bạc (5), Lo âu (5), Trầm cảm (5).</li>
                <li><strong>💊 7 Loại Thuốc điều trị (36 lá):</strong> Thuốc trị Rung giật (6) và 5 lá cho mỗi rối loạn còn lại (trừ Chứng biếng ăn). Mỗi thuốc đều có <strong>Tác dụng phụ</strong> để đối thủ gán thêm bệnh!</li>
                <li><strong>🛋️ Liệu pháp (5 lá):</strong> Chữa dứt điểm &amp; xoá sạch 1 rối loạn bất kỳ (duy nhất trị được Chứng biếng ăn, không tác dụng phụ).</li>
                <li><strong>⚡ Cơn bộc phát / Episode (10 lá):</strong> Đánh lên đối thủ để chọn kích hoạt hiệu ứng phạt của 1 Rối loạn chưa trị trên bảng tâm lý của họ!</li>
                <li><strong>🔀 Chẩn đoán sai (3 lá):</strong> Hoán đổi 1 rối loạn chưa trị giữa bạn và đối thủ.</li>
                <li><strong>🛡️ Kháng thuốc cao (3 lá):</strong> Gỡ bỏ 1 lá Thuốc đang gắn trên đối thủ do bị nhờn thuốc!</li>
              </ul>

              <h3>📦 Bản mở rộng: Booster Shot Expansion (+36 lá)</h3>
              <ul className="rules-list-cards">
                <li><strong>🌙 3 Rối loạn mới (12 lá):</strong> <em>Mất ngủ</em> (Episode: bỏ 1 lá &amp; người đánh rút 1 lá), <em>Hoang tưởng</em> (gỡ 1 thuốc), <em>Ám ảnh</em> (bị trộm 1 lá).</li>
                <li><strong>💊 3 Thuốc mới (15 lá) + 💉 Mũi Tiêm Tăng Cường (3 lá):</strong> Mũi tiêm vạn năng trị được <strong>mọi rối loạn</strong> (kể cả Chứng biếng ăn!), nhưng để lộ 2 tác dụng phụ <em>Mất ngủ + Hoang tưởng</em>!</li>
                <li><strong>🩺 Ý kiến thứ hai (3 lá):</strong> Rút ngay <strong>3 lá bài mới</strong>.</li>
                <li><strong>💉 Quá liều (3 lá):</strong> Gỡ 1 lá thuốc trên đối thủ &amp; ép họ bỏ ngẫu nhiên 1 lá bài!</li>
              </ul>
            </div>
          )}

          {game === 'catan' && (
            <div className="rules-section">
              <h3>🏝️ Luật chơi Catan (3–4 người chơi)</h3>
              <p>Xây dựng Đường, Làng và Thành phố trên hòn đảo 19 ô tài nguyên để đạt <strong>10 điểm Chiến Thắng</strong> đầu tiên!</p>
              <ul className="rules-list-cards">
                <li><strong>🏠 Khởi đầu:</strong> Lần lượt đặt 2 Làng + 2 Đường (Làng thứ 2 cho tài nguyên khởi đầu từ các ô đất kề cạnh).</li>
                <li><strong>🎲 Đổ 2 xúc xắc:</strong> Mọi Làng/Thành phố cạnh ô trùng số nhận +1/+2 tài nguyên. Đổ ra <strong>7</strong>: ai cầm &gt;7 lá mất một nửa &amp; di chuyển <strong>🏴‍☠️ Kẻ Cướp</strong> để chặn ô đất và cướp 1 lá!</li>
                <li><strong>🏗️ Xây dựng:</strong> Đường (🪵🧱) · Làng (🪵🧱🐑🌾, +1đ) · Thành phố (2🌾3🪨, +2đ &amp; sản xuất ×2) · Thẻ Phát Triển (🐑🌾🪨).</li>
                <li><strong>🏆 Danh hiệu:</strong> Con đường dài nhất ≥ 5 đoạn (<strong>+2đ</strong>) &amp; Quân đội lớn nhất ≥ 3 Hiệp Sĩ (<strong>+2đ</strong>).</li>
              </ul>
            </div>
          )}

          {game === 'raptor' && (
            <div className="rules-section">
              <h3>🦖 Luật chơi Raptor (Đối kháng 2 người)</h3>
              <p>Cuộc chiến bất đối xứng trên bàn rừng 6×9 giữa <strong>🦖 Mẹ Khủng Long + 5 Con</strong> và <strong>🔬 Đội Nhà Khoa Học</strong>.</p>
              <ul className="rules-list-cards">
                <li><strong>🃏 Chọn bài 1–9 đồng thời:</strong> Số <strong>nhỏ hơn</strong> kích hoạt <strong>Kỹ năng đặc biệt</strong>; số <strong>lớn hơn</strong> nhận <strong>Điểm Hành Động (AP = hiệu 2 số)</strong>!</li>
                <li><strong>🦖 Phe Khủng Long thắng:</strong> Cho <strong>3 Khủng Long Con trốn thoát</strong> ra cột mép trái/phải, hoặc tiêu diệt toàn bộ Nhà Khoa Học.</li>
                <li><strong>🔬 Phe Nhà Khoa Học thắng:</strong> Gây mê và <strong>bắt giữ 3 Khủng Long Con</strong>, hoặc bắn đủ <strong>5 thuốc mê</strong> hạ gục Mẹ Khủng Long!</li>
              </ul>
            </div>
          )}

          {game === 'seven-ronin' && (
            <div className="rules-section">
              <h3>⚔️ Luật chơi 7 Ronin (Đối kháng 2 người · 8 Vòng)</h3>
              <p><strong>⚔️ 7 Võ Sĩ Ronin</strong> bảo vệ 12 dân làng tại 6 khu vực chống lại <strong>🥷 40 tên Ninja</strong> tập kích trong 8 vòng!</p>
              <ul className="rules-list-cards">
                <li><strong>🎭 Phân bổ bí mật:</strong> Mỗi vòng 2 bên cùng bí mật đặt quân vào 6 khu vực (Ninja tung tối đa 7 quân/vòng).</li>
                <li><strong>🏯 Hiệu ứng khu vực:</strong> Cổng Làng (+1 thủ), Đền Thờ (hồi +1 HP), Tháp Canh (diệt thêm 1 Ninja), Lò Rèn (+1 sát thương).</li>
                <li><strong>🏆 Chiến thắng:</strong> Ronin trụ hết 8 vòng (hoặc diệt hết 40 Ninja) là thắng; Ninja diệt hết dân làng hoặc hết 7 Ronin là thắng!</li>
              </ul>
            </div>
          )}

          {game === 'mr-jack' && (
            <div className="rules-section">
              <h3>🕵️ Luật chơi Mr. Jack in New York (Đối kháng 2 người · 8 Vòng)</h3>
              <p>1 trong 8 nhân vật là <strong>Mr. Jack</strong> cải trang. Thám Tử phải suy luận và kết tội đúng trước hết 8 vòng!</p>
              <ul className="rules-list-cards">
                <li><strong>🔄 Luân phiên 4 nhân vật/vòng:</strong> Hai bên lần lượt di chuyển các nhân vật (1–3 ô, Madame đi 6 ô, hoặc dịch chuyển qua ga 🚇 Tàu điện ngầm).</li>
                <li><strong>💡 Kiểm tra Nhân chứng cuối vòng:</strong> Ai đứng cạnh đèn <strong>💡</strong> hoặc cạnh nhân vật khác là <em>Nhìn thấy</em>; đứng 1 mình trong tối là <em>Không nhìn thấy</em>. Nhân chứng tiết lộ trạng thái của Mr. Jack để loại trừ những người vô tội!</li>
                <li><strong>🏆 Chiến thắng:</strong> Thám Tử bấm <strong>🔍 Kết tội</strong> trúng Mr. Jack là thắng; Mr. Jack lên tàu <strong>⛵</strong> khi trong bóng tối (từ Vòng 2+) hoặc sống sót hết 8 vòng là thắng!</li>
              </ul>
            </div>
          )}

          {game === 'werewolf' && (
            <div className="rules-section">
              <h3>🐺 Luật chơi Ma Sói (5–16 người · 14 Vai trò tùy chỉnh)</h3>
              <p>
                Chủ phòng có thể <strong>tự chọn &amp; ghép 14 vai trò</strong> ngay tại Sảnh Phòng
                Chung trước khi bắt đầu! Server sẽ tự động làm Quản Trò điều phối Đêm và Ngày.
              </p>

              <h3>🌙 Ban Đêm &amp; ☀️ Ban Ngày</h3>
              <ol>
                <li><strong>🌙 Ban Đêm:</strong> Thần Tình Yêu (Đêm 1), Bảo Vệ, Phe Sói, Tiên Tri, Sói Tiên Tri hành động bí mật → sau đó Phù Thủy thấy nạn nhân bị cắn để quyết định Cứu / Độc.</li>
                <li><strong>☀️ Thảo luận &amp; Bỏ phiếu:</strong> Bật 🎙️ Mic hoặc 💬 Chat tranh luận, rồi bỏ phiếu treo cổ 1 người (hoặc phiếu trắng).</li>
              </ol>

              <h3>🎭 14 Vai trò nổi bật</h3>
              <ul className="rules-list-cards">
                <li><strong>🐺 Phe Sói:</strong> <em>Ma Sói</em>, <em>🩸 Sói Nguyền</em> (1x biến nạn nhân thành Sói), <em>🐾 Sói Con</em> (chết → đêm sau Sói cắn 2 người), <em>🔮🐺 Sói Tiên Tri</em> (soi chính xác vai).</li>
                <li><strong>🏡 Phe Dân:</strong> <em>🔮 Tiên Tri</em>, <em>🛡️ Bảo Vệ</em>, <em>🧙‍♀️ Phù Thủy</em> (1 Cứu + 1 Độc), <em>🔫 Thợ Săn</em> (chết bắn kéo 1 người), <em>👴 Già Làng</em> (2 mạng trước Sói), <em>⚔️ Hiệp Sĩ</em> (bị cắn chết đâm chết 1 Sói), <em>💘 Thần Tình Yêu</em> (ghép cặp đôi), <em>🎖️ Thị Trưởng</em> (phiếu ×2), <em>🧑‍🌾 Dân Làng</em>.</li>
                <li><strong>🤡 Phe Thứ 3 — Chán Đời:</strong> Chỉ cần bị treo cổ ban ngày là <strong>THẮNG NGAY LẬP TỨC</strong>!</li>
              </ul>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
