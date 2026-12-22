(function () {
    const STORAGE_KEY = 'sharvayaPosLang';

    const LANG_META = {
        en: { code: 'EN', label: 'English', native: 'English' },
        hi: { code: 'HI', label: 'Hindi', native: 'हिन्दी' },
        gu: { code: 'GU', label: 'Gujarati', native: 'ગુજરાતી' },
        fr: { code: 'FR', label: 'French', native: 'Français' }
    };

    // Exact phrase dictionary: English -> { hi, gu, fr }
    const PHRASES = {
        // Brand & Sections
        'Kitchen & POS': { hi: 'किचन और पीओएस', gu: 'કિચન અને પીઓએસ', fr: 'Cuisine & Caisse' },
        'Enjoy Every Bite': { hi: 'हर बाइट का आनंद लें', gu: 'દરેક બાઇટનો આનંદ માણો', fr: 'Savourez chaque bouchée' },
        'Front Desk & Service': { hi: 'फ्रंट डेस्क और सेवा', gu: 'ફ્રન્ટ ડેસ્ક અને સેવા', fr: 'Accueil & Service' },
        'Kitchen & Pantry': { hi: 'रसोई और पैंट्री', gu: 'રસોડું અને પેન્ટ્રી', fr: 'Cuisine & Garde-manger' },
        'Guests & Business': { hi: 'अतिथि और व्यवसाय', gu: 'મહેમાનો અને વ્યવસાય', fr: 'Clients & Activité' },

        // Sidebar & Topbar Navigation
        'Counter Billing': { hi: 'काउंटर बिलिंग', gu: 'કાઉન્ટર બિલિંગ', fr: 'Facturation Comptoir' },
        'POS Billing': { hi: 'पीओएस बिलिंग', gu: 'પીઓએસ બિલિંગ', fr: 'Caisse POS' },
        'POS Counter': { hi: 'पीओएस काउंटर', gu: 'પીઓએસ કાઉન્ટર', fr: 'Comptoir POS' },
        'Running KOTs': { hi: 'रनिंग KOT', gu: 'રનિંગ KOT', fr: 'Bons KOT actifs' },
        'Running KOT': { hi: 'रनिंग KOT', gu: 'રનિંગ KOT', fr: 'KOT en cours' },
        'Floor & Tables': { hi: 'फ्लोर और टेबल', gu: 'ફ્લોર અને ટેબલ', fr: 'Salle & Tables' },
        'Tables': { hi: 'टेबल', gu: 'ટેબલ', fr: 'Tables' },
        'Table Bookings': { hi: 'टेबल बुकिंग', gu: 'ટેબલ બુકિંગ', fr: 'Réservations' },
        'Bookings': { hi: 'बुकिंग', gu: 'બુકિંગ', fr: 'Réservations' },
        'Orders & Receipts': { hi: 'ऑर्डर और रसीदें', gu: 'ઓર્ડર અને રસીદો', fr: 'Commandes & Reçus' },
        'Orders': { hi: 'ऑर्डर', gu: 'ઓર્ડર', fr: 'Commandes' },
        'Online Delivery': { hi: 'ऑनलाइन डिलीवरी', gu: 'ઓનલાઈન ડિલિવરી', fr: 'Livraison en ligne' },
        'Kitchen Display': { hi: 'किचन डिस्प्ले', gu: 'કિચન ડિસ્પ્લે', fr: 'Écran Cuisine' },
        'Kitchen': { hi: 'रसोई', gu: 'રસોડું', fr: 'Cuisine' },
        'Food & Drink Menu': { hi: 'भोजन और पेय मेनू', gu: 'ફૂડ અને ડ્રિંક મેનુ', fr: 'Menu Plats & Boissons' },
        'Product Master': { hi: 'प्रोडक्ट मास्टर', gu: 'પ્રોડક્ટ માસ્ટર', fr: 'Catalogue Produits' },
        'Stock Posting': { hi: 'स्टॉक पोस्टिंग', gu: 'સ્ટોક પોસ્ટિંગ', fr: 'Mouvements de Stock' },
        'Pantry & Stock': { hi: 'पैंट्री और स्टॉक', gu: 'પેન્ટ્રી અને સ્ટોક', fr: 'Stock & Garde-manger' },
        'Vendor Purchases': { hi: 'विक्रेता खरीद', gu: 'વેન્ડર ખરીદી', fr: 'Achats Fournisseurs' },
        'Purchase & Stock Posting': { hi: 'खरीद और स्टॉक पोस्टिंग', gu: 'ખરીદી અને સ્ટોક પોસ્ટિંગ', fr: 'Achats & Entrées Stock' },
        'Overview': { hi: 'सारांश', gu: 'સારાંશ', fr: 'Vue d’ensemble' },
        'Dashboard': { hi: 'डैशबोर्ड', gu: 'ડેશબોર્ડ', fr: 'Tableau de bord' },
        'Guests & Loyalty': { hi: 'अतिथि और लॉयल्टी', gu: 'મહેમાનો અને લોયલ્ટી', fr: 'Clients & Fidélité' },
        'Staff & Shifts': { hi: 'स्टाफ और शिफ्ट', gu: 'સ્ટાફ અને શિફ્ટ', fr: 'Personnel & Services' },
        'Sales Reports': { hi: 'बिक्री रिपोर्ट', gu: 'વેચાણ રિપોર્ટ', fr: 'Rapports des Ventes' },
        'Menu & Demand Lab': { hi: 'मेनू और डिमांड लैब', gu: 'મેનુ અને ડિમાન્ડ લેબ', fr: 'Analyse Menu & Demande' },
        'Outlet Settings': { hi: 'आउटलेट सेटिंग्स', gu: 'આઉટલેટ સેટિંગ્સ', fr: 'Paramètres Point de Vente' },
        'Take Order': { hi: 'ऑर्डर लें', gu: 'ઓર્ડર લો', fr: 'Prendre Commande' },
        'Themes': { hi: 'थीम', gu: 'થીમ', fr: 'Thèmes' },
        'Sign Out': { hi: 'साइन आउट', gu: 'સાઇન આઉટ', fr: 'Déconnexion' },
        'Language': { hi: 'भाषा', gu: 'ભાષા', fr: 'Langue' },

        // POS Billing & Menu
        'All Menu': { hi: 'पूरा मेनू', gu: 'બધું મેનુ', fr: 'Tout le Menu' },
        'Starters': { hi: 'स्टार्टर्स', gu: 'સ્ટાર્ટર્સ', fr: 'Entrées' },
        'Main Course': { hi: 'मुख्य भोजन', gu: 'મેઇન કોર્સ', fr: 'Plats Principaux' },
        'Breads': { hi: 'रोटी और नान', gu: 'રોટલી અને નાન', fr: 'Pains & Naans' },
        'Rice & Biryani': { hi: 'चावल और बिरयानी', gu: 'ભાત અને બિરયાની', fr: 'Riz & Biryani' },
        'Beverages': { hi: 'पेय पदार्थ', gu: 'પીણાં', fr: 'Boissons' },
        'Desserts': { hi: 'मिठाइयाँ', gu: 'મીઠાઈ', fr: 'Desserts' },
        'AI Quick Order': { hi: 'AI त्वरित ऑर्डर', gu: 'AI ઝડપી ઓર્ડર', fr: 'Commande Rapide IA' },
        'Running': { hi: 'चल रहा है', gu: 'ચાલુ', fr: 'En cours' },
        'PURE VEG': { hi: 'शुद्ध शाकाहारी', gu: 'શુદ્ધ શાકાહારી', fr: 'VÉGÉTARIEN' },
        'NON-VEG': { hi: 'मांसाहारी', gu: 'માંસાહારી', fr: 'NON-VÉG' },
        'All': { hi: 'सभी', gu: 'બધું', fr: 'Tout' },
        'Veg': { hi: 'शाकाहारी', gu: 'શાકાહારી', fr: 'Vég' },
        'Non-Veg': { hi: 'मांसाहारी', gu: 'માંસાહારી', fr: 'Non-Vég' },
        'ADD': { hi: 'जोड़ें', gu: 'ઉમેરો', fr: 'AJOUTER' },
        'Add': { hi: 'जोड़ें', gu: 'ઉમેરો', fr: 'Ajouter' },

        // POS Cart & Settlement
        'Current Order': { hi: 'वर्तमान ऑर्डर', gu: 'હાલનો ઓર્ડર', fr: 'Commande Actuelle' },
        'Running Order': { hi: 'चल रहा ऑर्डर', gu: 'ચાલુ ઓર્ડર', fr: 'Commande en Cours' },
        'New': { hi: 'नया', gu: 'નવું', fr: 'Nouveau' },
        'Dine In': { hi: 'डाइन इन', gu: 'ડાઇન ઇન', fr: 'Sur place' },
        'Takeaway': { hi: 'टेकअवे', gu: 'ટેકઅવે', fr: 'À emporter' },
        'Delivery': { hi: 'डिलीवरी', gu: 'ડિલિવરી', fr: 'Livraison' },
        'Your Cart is Empty': { hi: 'आपका कार्ट खाली है', gu: 'તમારું કાર્ટ ખાલી છે', fr: 'Votre panier est vide' },
        'Tap any dish card from the menu to build the order': { hi: 'ऑर्डर बनाने के लिए मेनू से किसी भी डिश पर टैप करें', gu: 'ઓર્ડર બનાવવા માટે મેનુમાંથી કોઈપણ ડિશ પર ટેપ કરો', fr: 'Appuyez sur un plat du menu pour créer la commande' },
        'Subtotal': { hi: 'उप-योग', gu: 'પેટા કુલ', fr: 'Sous-total' },
        'Estimated Total': { hi: 'अनुमानित कुल', gu: 'અંદાજિત કુલ', fr: 'Total Estimé' },
        'Running Bill Total': { hi: 'चालू बिल कुल', gu: 'ચાલુ બિલ કુલ', fr: 'Total de la Note' },
        'Send KOT': { hi: 'KOT भेजें', gu: 'KOT મોકલો', fr: 'Envoyer KOT' },
        'Pay Now': { hi: 'अभी भुगतान करें', gu: 'હવે ચૂકવો', fr: 'Payer Maintenant' },
        'Extra KOT': { hi: 'अतिरिक्त KOT', gu: 'વધારાનું KOT', fr: 'KOT Supplémentaire' },
        'Settle & Pay': { hi: 'बिल चुकाएं', gu: 'બિલ ચૂકવો', fr: 'Régler & Payer' },
        'AI Smart Pairings': { hi: 'AI स्मार्ट पेयरिंग', gu: 'AI સ્માર્ટ પેરિંગ્સ', fr: 'Suggestions IA' },
        'Frequently Ordered Together': { hi: 'अक्सर साथ में ऑर्डर किया गया', gu: 'સામાન્ય રીતે સાથે ઓર્ડર કરાયેલ', fr: 'Souvent commandés ensemble' },
        'Print Receipt': { hi: 'रसीद प्रिंट करें', gu: 'રસીદ પ્રિન્ટ કરો', fr: 'Imprimer Reçu' },
        'Done': { hi: 'पूर्ण', gu: 'પૂર્ણ', fr: 'Terminé' },
        'Cancel': { hi: 'रद्द करें', gu: 'રદ કરો', fr: 'Annuler' },
        'Save & Continue': { hi: 'सहेजें और आगे बढ़ें', gu: 'સાચવો અને આગળ વધો', fr: 'Enregistrer & Continuer' },
        'Skip (Walk-in Guest)': { hi: 'छोड़ें (वॉक-इन अतिथि)', gu: 'છોડો (વોક-ઇન મહેમાન)', fr: 'Passer (Client de passage)' },

        // Purchase & Inventory & Common Actions
        'New Purchase Bill': { hi: 'नया खरीद बिल', gu: 'નવું ખરીદી બિલ', fr: 'Nouvelle Facture Achat' },
        'Stock Ledger': { hi: 'स्टॉक लेजर', gu: 'સ્ટોક લેજર', fr: 'Grand Livre Stock' },
        'Total Purchases': { hi: 'कुल खरीद', gu: 'કુલ ખરીદી', fr: 'Total Achats' },
        'Stock Posted': { hi: 'स्टॉक पोस्ट किया गया', gu: 'સ્ટોક પોસ્ટ થયું', fr: 'Stock Validé' },
        'Draft / Unposted': { hi: 'ड्राफ्ट / बाकी', gu: 'ડ્રાફ્ટ / બાકી', fr: 'Brouillon / En attente' },
        'Active Suppliers': { hi: 'सक्रिय विक्रेता', gu: 'સક્રિય સપ્લાયર્સ', fr: 'Fournisseurs Actifs' },
        'Filter': { hi: 'फ़िल्टर', gu: 'ફિલ્ટર', fr: 'Filtrer' },
        'Details': { hi: 'विवरण', gu: 'વિગતો', fr: 'Détails' },
        'Back to Bills': { hi: 'बिल पर वापस जाएं', gu: 'બિલ પર પાછા જાઓ', fr: 'Retour aux Factures' },
        'Back': { hi: 'वापस', gu: 'પાછા', fr: 'Retour' },
        'Add Item': { hi: 'आइटम जोड़ें', gu: 'આઇટમ ઉમેરો', fr: 'Ajouter Article' },
        'Save & Post Stock': { hi: 'सहेजें और स्टॉक पोस्ट करें', gu: 'સાચવો અને સ્ટોક પોસ્ટ કરો', fr: 'Enregistrer & Valider Stock' },
        'Print Voucher': { hi: 'वाउचर प्रिंट करें', gu: 'વાઉચર પ્રિન્ટ કરો', fr: 'Imprimer Bon' },
        'New Bill': { hi: 'नया बिल', gu: 'નવું બિલ', fr: 'Nouvelle Note' },
        'Supplier': { hi: 'विक्रेता', gu: 'સપ્લાયર', fr: 'Fournisseur' },
        'Date': { hi: 'तारीख', gu: 'તારીખ', fr: 'Date' },
        'Items': { hi: 'आइटम', gu: 'આઇટમ્સ', fr: 'Articles' },
        'Total Amount': { hi: 'कुल राशि', gu: 'કુલ રકમ', fr: 'Montant Total' },
        'Payment': { hi: 'भुगतान', gu: 'ચુકવણી', fr: 'Paiement' },
        'Stock Status': { hi: 'स्टॉक स्थिति', gu: 'સ્ટોક સ્થિતિ', fr: 'État du Stock' },
        'Actions': { hi: 'कार्रवाई', gu: 'કાર્યવાહી', fr: 'Actions' },
        'Paid': { hi: 'भुगतान हो गया', gu: 'ચૂકવેલ', fr: 'Payé' },
        'Pending': { hi: 'लंबित', gu: 'બાકી', fr: 'En attente' },
        'Partial': { hi: 'आंशिक', gu: 'આંશિક', fr: 'Partiel' },
        'Opening Stock': { hi: 'प्रारंभिक स्टॉक', gu: 'પ્રારંભિક સ્ટોક', fr: 'Stock Initial' },
        'Incoming': { hi: 'आवक', gu: 'આવક', fr: 'Entrées' },
        'Outgoing': { hi: 'जावक', gu: 'જાવક', fr: 'Sorties' },
        'Closing Stock': { hi: 'अंतिम स्टॉक', gu: 'આખરી સ્ટોક', fr: 'Stock Final' },
        'Add Product': { hi: 'उत्पाद जोड़ें', gu: 'પ્રોડક્ટ ઉમેરો', fr: 'Ajouter Produit' },
        'Save': { hi: 'सहेजें', gu: 'સાચવો', fr: 'Enregistrer' },
        'Close': { hi: 'बंद करें', gu: 'બંધ કરો', fr: 'Fermer' },
        'Search': { hi: 'खोजें', gu: 'શોધો', fr: 'Rechercher' },
        'Status': { hi: 'स्थिति', gu: 'સ્થિતિ', fr: 'Statut' }
    };

    const PLACEHOLDERS = {
        'Search dishes by name (e.g. Veg Biryani, Shahi Paneer, Paneer Tikka...)': {
            hi: 'नाम से डिश खोजें (जैसे वेज बिरयानी, शाही पनीर, पनीर टिक्का...)',
            gu: 'નામથી ડિશ શોધો (દા.ત. વેજ બિરયાની, શાહી પનીર, પનીર ટિક્કા...)',
            fr: 'Rechercher un plat (ex. Veg Biryani, Shahi Paneer, Paneer Tikka...)'
        },
        'Search bill #, supplier...': {
            hi: 'बिल #, विक्रेता खोजें...',
            gu: 'બિલ #, સપ્લાયર શોધો...',
            fr: 'Rechercher facture #, fournisseur...'
        },
        'Search by name or mobile number...': {
            hi: 'नाम या मोबाइल नंबर से खोजें...',
            gu: 'નામ અથવા મોબાઇલ નંબરથી શોધો...',
            fr: 'Rechercher par nom ou numéro de mobile...'
        }
    };

    // Build case-insensitive & trimmed lookup for fast translation
    const normalizedPhraseMap = new Map();
    Object.keys(PHRASES).forEach(k => {
        normalizedPhraseMap.set(k.trim(), PHRASES[k]);
    });

    const originalTextMap = new WeakMap();
    const originalPlaceholderMap = new WeakMap();

    let currentLang = localStorage.getItem(STORAGE_KEY) || 'en';
    if (!LANG_META[currentLang]) currentLang = 'en';

    let isApplying = false;
    let observerTimer = null;

    function translateTextNode(node, lang) {
        if (!node || node.nodeType !== Node.TEXT_NODE) return;
        const parent = node.parentElement;
        if (!parent) return;
        const tag = parent.tagName;
        if (tag === 'SCRIPT' || tag === 'STYLE' || tag === 'TEXTAREA' || tag === 'OPTION' || tag === 'CODE' || tag === 'PRE') return;
        if (parent.closest('[data-no-i18n="true"]')) return;

        if (!originalTextMap.has(node)) {
            originalTextMap.set(node, node.nodeValue);
        }
        const orig = originalTextMap.get(node);
        if (!orig || !orig.trim()) return;

        if (lang === 'en') {
            if (node.nodeValue !== orig) node.nodeValue = orig;
            return;
        }

        // Preserve leading/trailing whitespace & emoji prefixes like "🍽️ Dine In"
        const match = orig.match(/^(\s*(?:[\u{1F300}-\u{1FAFF}\u{2600}-\u{27BF}\uFE0F]+\s*)?)(.+?)(\s*)$/u);
        if (!match) return;
        const prefix = match[1] || '';
        const core = match[2].trim();
        const suffix = match[3] || '';

        const entry = normalizedPhraseMap.get(core);
        if (entry && entry[lang]) {
            const nextVal = `${prefix}${entry[lang]}${suffix}`;
            if (node.nodeValue !== nextVal) node.nodeValue = nextVal;
        }
    }

    function translatePlaceholders(root, lang) {
        const inputs = (root.querySelectorAll ? root.querySelectorAll('input[placeholder], textarea[placeholder]') : []);
        inputs.forEach(el => {
            if (!originalPlaceholderMap.has(el)) {
                originalPlaceholderMap.set(el, el.getAttribute('placeholder') || '');
            }
            const orig = originalPlaceholderMap.get(el);
            if (lang === 'en') {
                if (el.getAttribute('placeholder') !== orig) el.setAttribute('placeholder', orig);
                return;
            }
            const entry = PLACEHOLDERS[orig];
            if (entry && entry[lang]) {
                el.setAttribute('placeholder', entry[lang]);
            }
        });
    }

    function applyTranslations(root = document.body, lang = currentLang) {
        if (!root || isApplying) return;
        isApplying = true;
        try {
            const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT, null);
            let node;
            while ((node = walker.nextNode())) {
                translateTextNode(node, lang);
            }
            translatePlaceholders(root, lang);
        } finally {
            isApplying = false;
        }
    }

    function updateSwitcherUI(lang) {
        const meta = LANG_META[lang] || LANG_META.en;
        const badge = document.getElementById('currentLangLabel');
        if (badge) badge.textContent = meta.native;

        document.querySelectorAll('.lang-option-item').forEach(btn => {
            const isSel = btn.getAttribute('data-lang') === lang;
            btn.classList.toggle('active', isSel);
            const check = btn.querySelector('.lang-check');
            if (check) check.classList.toggle('d-none', !isSel);
        });
    }

    window.setAppLanguage = function (lang, showNotice = true) {
        if (!LANG_META[lang]) lang = 'en';
        currentLang = lang;
        localStorage.setItem(STORAGE_KEY, lang);
        document.cookie = `${STORAGE_KEY}=${lang}; path=/; max-age=31536000; SameSite=Lax`;
        document.documentElement.lang = lang;

        updateSwitcherUI(lang);
        applyTranslations(document.body, lang);

        if (showNotice && typeof window.showPosToast === 'function') {
            const names = {
                en: 'Language switched to English',
                hi: 'भाषा हिन्दी में बदल दी गई है',
                gu: 'ભાષા ગુજરાતીમાં બદલાઈ ગઈ છે',
                fr: 'Langue changée en Français'
            };
            window.showPosToast(names[lang], 'info', null, LANG_META[lang].native);
        }
    };

    window.getAppLanguage = function () {
        return currentLang;
    };

    function initI18n() {
        document.documentElement.lang = currentLang;
        updateSwitcherUI(currentLang);
        if (currentLang !== 'en') {
            applyTranslations(document.body, currentLang);
        }

        const observer = new MutationObserver(() => {
            if (currentLang === 'en' || isApplying) return;
            clearTimeout(observerTimer);
            observerTimer = setTimeout(() => applyTranslations(document.body, currentLang), 60);
        });
        observer.observe(document.body, { childList: true, subtree: true });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initI18n);
    } else {
        initI18n();
    }
})();
