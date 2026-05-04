// ═══════════════════════════════════════════════════════════════════════════
//  TAVLA OYUNU — SignalR İSTEMCİ
// ═══════════════════════════════════════════════════════════════════════════

let connection = null;
let myColor = null;       // "Beyaz" veya "Siyah"
let currentBoard = null;  // Sunucudan gelen tahta durumu
let selectedPoint = null; // Seçilen kaynak hane (-1 = bar, 0-23 = hane)
let gameId = null;
let isMyTurn = false;
let diceRolled = false;

// ═══════════════════════════════════════════════════════════════════════════
//  BAĞLANTI & OYUN BAŞLATMA
// ═══════════════════════════════════════════════════════════════════════════

function joinGame(oyunModu) {
    // oyunModu: 0 = Robot, 1 = Kendine karşı, 2 = Online
    const name = document.getElementById('playerName').value.trim();
    const room = document.getElementById('gameId').value.trim();

    if (!name) { alert('Lütfen adınızı girin.'); return; }
    if (!room) { alert('Lütfen oda kodu girin.'); return; }

    gameId = room;

    // SignalR bağlantısı kur
    connection = new signalR.HubConnectionBuilder()
        .withUrl("/tavlaHub")
        .withAutomaticReconnect()
        .build();

    registerHandlers();

    connection.start()
        .then(() => {
            console.log("SignalR bağlantısı kuruldu.");
            connection.invoke("JoinGame", gameId, name, oyunModu);
        })
        .catch(err => {
            console.error("Bağlantı hatası:", err);
            alert("Sunucuya bağlanılamadı: " + err.message);
        });
}

// ═══════════════════════════════════════════════════════════════════════════
//  SIGNALR OLAY DİNLEYİCİLERİ
// ═══════════════════════════════════════════════════════════════════════════

function updatePlayerDots() {
    const playerDot = document.querySelector('#playerInfo .player-dot');
    const opponentDot = document.querySelector('#opponentInfo .player-dot');

    // Kendi rengimize göre dot'ları ayarla
    if (myColor === "Beyaz") {
        playerDot.className = 'player-dot beyaz-dot';
        opponentDot.className = 'player-dot siyah-dot';
    } else {
        playerDot.className = 'player-dot siyah-dot';
        opponentDot.className = 'player-dot beyaz-dot';
    }
}

function registerHandlers() {
    connection.on("RenkAtandi", (renk, oyuncuAdi) => {
        myColor = renk;
        console.log("Renk atandı:", renk, oyuncuAdi);
        document.getElementById('playerName2').textContent = oyuncuAdi + " (Ben)";
        updatePlayerDots();
        addMessage("🎨 Renginiz: " + renk);
    });

    connection.on("OyunBasladi", (data) => {
        console.log("Oyun başladı:", data);
        document.getElementById('lobby').classList.add('hidden');
        document.getElementById('gameScreen').classList.remove('hidden');

        // Rakip adını ve rengini ayarla
        const opponentColor = myColor === "Beyaz" ? "Siyah" : "Beyaz";
        const opponentName = myColor === "Beyaz" ? data.siyah : data.beyaz;
        document.getElementById('opponentName').textContent = opponentName ? opponentName + " (" + opponentColor + ")" : '...';

        updatePlayerDots();

        currentBoard = data.tahta;
        console.log("Tahta durumu:", currentBoard);
        renderBoard();
        updateTurnState();

        addMessage("🎮 Oyun başladı! " + data.beyaz + " vs " + data.siyah);
    });

    // İlk oyuncu online modda odaya katıldığında (rakip beklerken)
    connection.on("BeklemeModuBaslat", (data) => {
        console.log("Bekleme modu:", data);
        document.getElementById('lobby').classList.add('hidden');
        document.getElementById('gameScreen').classList.remove('hidden');

        // Rakip henüz yok, "..." göster
        document.getElementById('opponentName').textContent = '...';
        document.getElementById('playerName2').textContent = data.oyuncuAdi + " (Ben)";

        updatePlayerDots();

        currentBoard = data.tahta;
        renderBoard();
        updateStatusText("Rakip bekleniyor...");

        addMessage("⏳ Odaya katıldınız. Rakip bekleniyor...");
    });

    // Rakip odaya katıldığında
    connection.on("RakipKatildi", (rakipAdi) => {
        console.log("Rakip katıldı:", rakipAdi);
        const opponentColor = myColor === "Beyaz" ? "Siyah" : "Beyaz";
        document.getElementById('opponentName').textContent = rakipAdi + " (" + opponentColor + ")";
        addMessage("👋 " + rakipAdi + " odaya katıldı!");
    });

    connection.on("ZarAtildi", (data) => {
        console.log("Zar atıldı:", data);
        // Zar animasyonu
        const d1 = document.getElementById('dice1');
        const d2 = document.getElementById('dice2');
        d1.classList.add('rolling');
        d2.classList.add('rolling');

        setTimeout(() => {
            d1.classList.remove('rolling');
            d2.classList.remove('rolling');
            d1.textContent = getDiceEmoji(data.zar1);
            d2.textContent = getDiceEmoji(data.zar2);
        }, 500);

        if (currentBoard) {
            currentBoard.kalanZarlar = data.kalanZarlar;
            diceRolled = true;
            renderRemainingDice();
            updateTurnState();
        }
    });

    connection.on("HamleYapildi", (data) => {
        console.log("Hamle yapıldı:", data);
        clearSelection();
    });

    connection.on("TahtaGuncellendi", (tahta) => {
        console.log("Tahta güncellendi:", tahta);
        currentBoard = tahta;
        renderBoard();
        updateTurnState();
    });

    connection.on("SiraDegisti", (data) => {
        console.log("Sıra değişti:", data);
        diceRolled = false;

        updateTurnState();
        updateStatusText("Sıra: " + data.oyuncuAdi + " (" + data.siraKimde + ")");
    });

    connection.on("OyunBitti", (data) => {
        const modal = document.getElementById('gameOverModal');
        const icon = document.getElementById('modalIcon');
        const title = document.getElementById('modalTitle');
        const msg = document.getElementById('modalMessage');

        if (data.kazanan === myColor) {
            icon.textContent = "🏆";
            title.textContent = "Tebrikler!";
            msg.textContent = data.kazananOyuncu + " (" + data.kazanan + ") kazandı!";
        } else {
            icon.textContent = "😔";
            title.textContent = "Oyun Bitti";
            msg.textContent = data.kazananOyuncu + " kazandı.";
        }
        modal.classList.remove('hidden');
    });

    connection.on("OyuncuAyrildi", (oyuncuAdi) => {
        addMessage("⚠️ " + oyuncuAdi + " ayrıldı.");
    });

    connection.on("BilgiMesaji", (mesaj) => {
        addMessage(mesaj);
    });

    connection.on("Hata", (mesaj) => {
        console.error("Hata:", mesaj);
        addMessage("❌ " + mesaj);
    });

    connection.onreconnecting(() => {
        updateStatusText("Yeniden bağlanılıyor...");
    });

    connection.onreconnected(() => {
        updateStatusText("Bağlantı yeniden kuruldu.");
    });
}

// ═══════════════════════════════════════════════════════════════════════════
//  ZAR ATMA
// ═══════════════════════════════════════════════════════════════════════════

function rollDice() {
    if (!connection) { console.error("Bağlantı yok"); return; }
    console.log("Zar atılıyor... isMyTurn:", isMyTurn, "diceRolled:", diceRolled);
    connection.invoke("RollDice", gameId).catch(err => console.error("RollDice hatası:", err));
}

// ═══════════════════════════════════════════════════════════════════════════
//  BEAR-OFF (Dışarı çıkarma)
// ═══════════════════════════════════════════════════════════════════════════

function bearOff() {
    if (selectedPoint === null || selectedPoint < 0) return;
    connection.invoke("MovePiece", gameId, selectedPoint, -1).catch(err => console.error(err));
    clearSelection();
}

// ═══════════════════════════════════════════════════════════════════════════
//  TAHTA ÇİZİMİ
// ═══════════════════════════════════════════════════════════════════════════

function renderBoard() {
    if (!currentBoard) return;

    // Üst sol: haneler 12-17 (soldan sağa)
    renderQuadrant('quadTopLeft', 12, 17, 'top');
    // Üst sağ: haneler 18-23
    renderQuadrant('quadTopRight', 18, 23, 'top');
    // Alt sol: haneler 11-6 (soldan sağa = azalan)
    renderQuadrant('quadBottomLeft', 11, 6, 'bottom');
    // Alt sağ: haneler 5-0
    renderQuadrant('quadBottomRight', 5, 0, 'bottom');

    // Bar pulları
    renderBarPieces();

    // Bear-off sayıları
    document.getElementById('beyazDisari').textContent = currentBoard.beyazDisari || 0;
    document.getElementById('siyahDisari').textContent = currentBoard.siyahDisari || 0;

    // Kırık pul göstergesi
    updateCapturedDisplay();

    // Bear-off butonu
    updateBearOffButton();
}

function renderQuadrant(containerId, startIdx, endIdx, position) {
    const container = document.getElementById(containerId);
    container.innerHTML = '';

    const step = startIdx <= endIdx ? 1 : -1;
    let idx = startIdx;

    while (true) {
        const point = createPointElement(idx, position);
        container.appendChild(point);
        if (idx === endIdx) break;
        idx += step;
    }
}

function createPointElement(haneIndex, position) {
    const div = document.createElement('div');
    const isEven = haneIndex % 2 === 0;
    div.className = `point point-${position} ${isEven ? 'point-dark' : 'point-light'}`;
    div.dataset.index = haneIndex;

    const hane = currentBoard.haneler[haneIndex];

    if (hane && hane.adet > 0 && hane.renk !== null && hane.renk !== undefined) {
        const maxShow = 5;
        const count = hane.adet;
        const showCount = Math.min(count, maxShow);

        for (let i = 0; i < showCount; i++) {
            const piece = document.createElement('div');
            const renkClass = hane.renk === 0 ? 'piece-beyaz' : 'piece-siyah';
            piece.className = `piece ${renkClass}`;

            // Son pulda sayıyı göster
            if (i === showCount - 1 && count > 1) {
                piece.textContent = count;
                piece.classList.add('piece-stacked');
            }

            div.appendChild(piece);
        }
    }

    // Tıklama olayı
    div.addEventListener('click', () => onPointClick(haneIndex));

    return div;
}

function renderBarPieces() {
    const beyazBar = document.getElementById('beyazBar');
    const siyahBar = document.getElementById('siyahBar');
    beyazBar.innerHTML = '';
    siyahBar.innerHTML = '';

    if ((currentBoard.beyazKirik || 0) > 0) {
        const p = document.createElement('div');
        p.className = 'piece piece-beyaz bar-piece';
        p.textContent = currentBoard.beyazKirik;
        p.classList.add('piece-stacked');
        p.style.cursor = 'pointer';
        p.addEventListener('click', (e) => {
            e.stopPropagation();
            if (getActiveColor() === 0 && diceRolled) {
                selectSource(-1);
            }
        });
        beyazBar.appendChild(p);
    }

    if ((currentBoard.siyahKirik || 0) > 0) {
        const p = document.createElement('div');
        p.className = 'piece piece-siyah bar-piece';
        p.textContent = currentBoard.siyahKirik;
        p.classList.add('piece-stacked');
        p.style.cursor = 'pointer';
        p.addEventListener('click', (e) => {
            e.stopPropagation();
            if (getActiveColor() === 1 && diceRolled) {
                selectSource(-1);
            }
        });
        siyahBar.appendChild(p);
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  HAMLE SEÇİMİ
// ═══════════════════════════════════════════════════════════════════════════

function getActiveColor() {
    return myColor === "Beyaz" ? 0 : 1;
}

function onPointClick(haneIndex) {
    if (!diceRolled) {
        console.log("Zar henüz atılmadı");
        return;
    }

    const hane = currentBoard.haneler[haneIndex];
    const activeRenk = getActiveColor();

    if (selectedPoint === null) {
        // Kaynak seçimi — aktif oyuncunun pulu mu?
        if (hane && hane.renk === activeRenk && hane.adet > 0) {
            selectSource(haneIndex);
        }
    } else {
        // Hedef seçimi
        if (haneIndex === selectedPoint) {
            clearSelection();
        } else {
            // Hamleyi sunucuya gönder
            connection.invoke("MovePiece", gameId, selectedPoint, haneIndex)
                .catch(err => console.error(err));
            clearSelection();
        }
    }
}

function selectSource(index) {
    clearSelection();
    selectedPoint = index;

    if (index >= 0) {
        const pointEl = document.querySelector(`.point[data-index="${index}"]`);
        if (pointEl) {
            pointEl.classList.add('selected');
            const pieces = pointEl.querySelectorAll('.piece');
            pieces.forEach(p => p.classList.add('selected-piece'));
        }
    } else {
        // Bar seçimi — hangi bar seçilecek
        const activeRenk = getActiveColor();
        const barEl = activeRenk === 0
            ? document.getElementById('barBottom')
            : document.getElementById('barTop');
        barEl.style.boxShadow = '0 0 15px rgba(240, 192, 64, 0.5)';
    }

    // Geçerli hedefleri işaretle
    highlightValidTargets(index);

    // Bear-off butonu güncelle
    updateBearOffButton();
}

function clearSelection() {
    selectedPoint = null;

    document.querySelectorAll('.point.selected').forEach(el => el.classList.remove('selected'));
    document.querySelectorAll('.piece.selected-piece').forEach(el => el.classList.remove('selected-piece'));
    document.querySelectorAll('.point.valid-target').forEach(el => el.classList.remove('valid-target'));

    document.getElementById('barBottom').style.boxShadow = '';
    document.getElementById('barTop').style.boxShadow = '';

    updateBearOffButton();
}

function highlightValidTargets(fromIndex) {
    if (!currentBoard || !currentBoard.kalanZarlar) return;

    const uniqueDice = [...new Set(currentBoard.kalanZarlar)];
    const activeRenk = getActiveColor();
    const isBeyaz = activeRenk === 0;

    uniqueDice.forEach(zar => {
        let target;
        if (fromIndex === -1) {
            // Bardan giriş
            target = isBeyaz ? zar - 1 : 24 - zar;
        } else {
            target = isBeyaz ? fromIndex + zar : fromIndex - zar;
        }

        if (target >= 0 && target <= 23) {
            const targetHane = currentBoard.haneler[target];
            const rakipRenk = activeRenk === 0 ? 1 : 0;

            // Hedef kapalı değilse işaretle
            if (!targetHane || targetHane.renk === null || targetHane.renk === undefined ||
                targetHane.renk === activeRenk || (targetHane.renk === rakipRenk && targetHane.adet <= 1)) {
                const el = document.querySelector(`.point[data-index="${target}"]`);
                if (el) el.classList.add('valid-target');
            }
        }
    });
}

// ═══════════════════════════════════════════════════════════════════════════
//  UI GÜNCELLEME
// ═══════════════════════════════════════════════════════════════════════════

function updateTurnState() {
    if (!currentBoard) {
        console.log("updateTurnState: currentBoard yok");
        return;
    }

    const siraBeyazda = currentBoard.siraBeyazda;
    const hasRemainingDice = currentBoard.kalanZarlar && currentBoard.kalanZarlar.length > 0;

    isMyTurn = (myColor === "Beyaz" && siraBeyazda) || (myColor === "Siyah" && !siraBeyazda);

    const btnRoll = document.getElementById('btnRollDice');

    // Zar butonu: sıra bizdeyse VE zar atılmamışsa aktif
    btnRoll.disabled = !isMyTurn || hasRemainingDice;
    diceRolled = hasRemainingDice;

    console.log("updateTurnState:", {
        siraBeyazda, isMyTurn, hasRemainingDice, diceRolled,
        myColor, btnDisabled: btnRoll.disabled
    });

    // Aktif oyuncu vurgusu
    const playerInfo = document.getElementById('playerInfo');
    const opponentInfo = document.getElementById('opponentInfo');

    if (isMyTurn) {
        playerInfo.classList.add('active-turn');
        opponentInfo.classList.remove('active-turn');
        updateStatusText(hasRemainingDice ? "Sıra sizde — hamle yapın!" : "Sıra sizde — zar atın!");
    } else {
        playerInfo.classList.remove('active-turn');
        opponentInfo.classList.add('active-turn');
        updateStatusText("Rakibin sırası...");
    }

    renderRemainingDice();
}

function renderRemainingDice() {
    const container = document.getElementById('remainingDice');
    container.innerHTML = '';

    if (currentBoard && currentBoard.kalanZarlar) {
        currentBoard.kalanZarlar.forEach(z => {
            const el = document.createElement('div');
            el.className = 'remaining-die';
            el.textContent = z;
            container.appendChild(el);
        });
    }
}

function updateCapturedDisplay() {
    const pc = document.getElementById('playerCaptured');
    const oc = document.getElementById('opponentCaptured');

    const beyazKirik = currentBoard.beyazKirik || 0;
    const siyahKirik = currentBoard.siyahKirik || 0;

    if (myColor === "Beyaz") {
        pc.textContent = beyazKirik > 0 ? `⛔ ${beyazKirik} kırık` : '';
        oc.textContent = siyahKirik > 0 ? `⛔ ${siyahKirik} kırık` : '';
    } else {
        pc.textContent = siyahKirik > 0 ? `⛔ ${siyahKirik} kırık` : '';
        oc.textContent = beyazKirik > 0 ? `⛔ ${beyazKirik} kırık` : '';
    }
}

function updateBearOffButton() {
    const btn = document.getElementById('btnBearOff');
    btn.style.display = (selectedPoint !== null && selectedPoint >= 0 && diceRolled) ? 'inline-block' : 'none';
}

function updateStatusText(text) {
    document.getElementById('gameStatus').textContent = text;
}

function addMessage(text) {
    const list = document.getElementById('messagesList');
    const div = document.createElement('div');
    div.className = 'msg';
    const time = new Date().toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit', second: '2-digit' });
    div.textContent = `[${time}] ${text}`;
    list.prepend(div);

    // Max 50 mesaj tut
    while (list.children.length > 50) {
        list.removeChild(list.lastChild);
    }
}

function getDiceEmoji(val) {
    const emojis = ['', '⚀', '⚁', '⚂', '⚃', '⚄', '⚅'];
    return emojis[val] || val;
}

// ═══════════════════════════════════════════════════════════════════════════
//  BEAR-OFF ZONE TIKLAMA
// ═══════════════════════════════════════════════════════════════════════════

document.addEventListener('DOMContentLoaded', () => {
    document.getElementById('bearoffBottom').addEventListener('click', () => {
        if (selectedPoint !== null && selectedPoint >= 0) {
            const activeRenk = getActiveColor();
            if (activeRenk === 0) { // Beyaz bear-off
                connection.invoke("MovePiece", gameId, selectedPoint, -1).catch(err => console.error(err));
                clearSelection();
            }
        }
    });

    document.getElementById('bearoffTop').addEventListener('click', () => {
        if (selectedPoint !== null && selectedPoint >= 0) {
            const activeRenk = getActiveColor();
            if (activeRenk === 1) { // Siyah bear-off
                connection.invoke("MovePiece", gameId, selectedPoint, -1).catch(err => console.error(err));
                clearSelection();
            }
        }
    });
});
