(function () {
    "use strict";

    const cfg = window.tripRouteConfig;
    if (!cfg || !document.getElementById("tripRouteMap")) return;

    const $ = id => document.getElementById(id);
    const esc = v => String(v).replace(/[&<>"']/g, c =>
        ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#039;" }[c]));
    const fa = (n, d = 1) =>
        Number(n).toLocaleString("fa-IR", { maximumFractionDigits: d });
    const validCoord = (lat, lng) =>
        Number.isFinite(lat) && Number.isFinite(lng) &&
        Math.abs(lat) <= 90 && Math.abs(lng) <= 180;

    function haversineKm(a, b) {
        const rad = v => v * Math.PI / 180;
        const dLat = rad(b[0] - a[0]);
        const dLon = rad(b[1] - a[1]);
        const h = Math.sin(dLat / 2) ** 2 +
            Math.cos(rad(a[0])) * Math.cos(rad(b[0])) * Math.sin(dLon / 2) ** 2;
        return 6371 * 2 * Math.atan2(Math.sqrt(h), Math.sqrt(1 - h));
    }

    function formatDistance(meters) {
        return fa(meters / 1000) + " کیلومتر";
    }

    function formatDuration(seconds) {
        const total = Math.round(seconds / 60);
        const h = Math.floor(total / 60);
        const m = total % 60;
        if (h > 0 && m > 0) return fa(h, 0) + " ساعت و " + fa(m, 0) + " دقیقه";
        if (h > 0) return fa(h, 0) + " ساعت";
        return fa(m, 0) + " دقیقه";
    }

    // ---------- توقف‌ها: مبدأ، نقاط (به ترتیب Order سرور)، مقصد ----------
    const origin = cfg.origin
        ? {
            kind: "origin", name: cfg.origin.name,
            latitude: Number(cfg.origin.latitude), longitude: Number(cfg.origin.longitude)
        }
        : null;
    const destination = cfg.destination
        ? {
            kind: "destination", name: cfg.destination.name,
            latitude: Number(cfg.destination.latitude), longitude: Number(cfg.destination.longitude)
        }
        : null;

    const pointMap = new Map(); // id -> point
    (cfg.points || []).forEach(function (p) {
        const pt = {
            kind: "point", id: p.id, name: p.name, description: p.description, date: p.date,
            latitude: Number(p.latitude), longitude: Number(p.longitude)
        };
        if (validCoord(pt.latitude, pt.longitude)) pointMap.set(pt.id, pt);
    });
    let pointOrder = Array.from(pointMap.keys()); // ترتیب فعلی نقاط روی نقشه

    const stops = [];
    function rebuildStops() {
        stops.length = 0;
        if (origin) stops.push(origin);
        pointOrder.forEach(id => { if (pointMap.has(id)) stops.push(pointMap.get(id)); });
        if (destination) stops.push(destination);
    }
    rebuildStops();

    const stopKey = s => s.kind === "point" ? "point-" + s.id : s.kind;
    const stopElement = s =>
        document.querySelector('[data-stop-key="' + stopKey(s) + '"]');

    // ---------- نقشه ----------
    const map = L.map("tripRouteMap");
    L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
    }).addTo(map);

    function addStopMarker(s) {
        const pos = [s.latitude, s.longitude];
        let layer, popup;
        if (s.kind === "point") {
            layer = L.marker(pos);
            popup = "<strong>" + esc(s.name) + "</strong><br>" + esc(s.date) +
                (s.description ? "<br>" + esc(s.description) : "");
        } else {
            const isOrigin = s.kind === "origin";
            layer = L.circleMarker(pos, {
                radius: 10, color: "#fff", weight: 3,
                fillColor: isOrigin ? "#0d6efd" : "#dc3545", fillOpacity: 1
            });
            popup = "<strong>" + esc(s.name) + "</strong><br>" +
                (isOrigin ? "مبدأ سفر" : "مقصد نهایی سفر");
        }
        layer.addTo(map).bindPopup(popup);
    }

    const bounds = [];
    stops.forEach(function (s) {
        bounds.push([s.latitude, s.longitude]);
        addStopMarker(s);
    });

    if (bounds.length === 0) map.setView([32.4, 53.7], 5);
    else if (bounds.length === 1) map.setView(bounds[0], 12);
    else map.fitBounds(bounds, { padding: [30, 30], maxZoom: 13 });

    setTimeout(() => map.invalidateSize(), 200);

    // ---------- جست‌وجوی مکان (فقط نمایش) ----------
    (function setupSearch() {
        const input = $("mapPlaceSearch");
        const button = $("mapPlaceSearchButton");
        const status = $("mapSearchStatus");
        const results = $("mapSearchResults");
        if (!input || !button) return;

        let marker = null;

        async function search() {
            const query = input.value.trim();
            results.replaceChildren();
            status.textContent = "";

            if (!query) {
                status.textContent = "ابتدا نام شهر یا مکان موردنظر را وارد کن.";
                input.focus();
                return;
            }

            button.disabled = true;
            status.textContent = "در حال جست‌وجوی مکان...";

            try {
                const url = "https://nominatim.openstreetmap.org/search?format=jsonv2" +
                    "&q=" + encodeURIComponent(query) + "&limit=5&accept-language=fa";
                const response = await fetch(url);
                if (!response.ok) throw new Error("search failed");
                const found = await response.json();

                if (!found.length) {
                    status.textContent = "مکانی پیدا نشد. عبارت دیگری جست‌وجو کن.";
                    return;
                }

                status.textContent = "برای نمایش روی نقشه، یکی از نتایج را انتخاب کن:";
                found.forEach(function (place) {
                    const item = document.createElement("button");
                    item.type = "button";
                    item.className = "list-group-item list-group-item-action text-end";
                    item.textContent = place.display_name;
                    item.addEventListener("click", function () {
                        const lat = Number(place.lat);
                        const lng = Number(place.lon);
                        if (!validCoord(lat, lng)) {
                            status.textContent = "مختصات این نتیجه معتبر نیست.";
                            return;
                        }
                        if (marker) marker.setLatLng([lat, lng]);
                        else marker = L.marker([lat, lng]).addTo(map);
                        marker.bindPopup("<strong>" + esc(place.display_name) + "</strong>").openPopup();
                        map.setView([lat, lng], 14);
                        status.textContent = "مکان روی نقشه نمایش داده شد.";
                        results.replaceChildren();
                    });
                    results.appendChild(item);
                });
            } catch (error) {
                console.error("Place search error:", error);
                status.textContent = "جست‌وجوی مکان انجام نشد. اتصال اینترنت را بررسی کن.";
            } finally {
                button.disabled = false;
            }
        }

        button.addEventListener("click", search);
        input.addEventListener("keydown", function (e) {
            if (e.key === "Enter") { e.preventDefault(); search(); }
        });
    })();

    // ---------- پنجره تأیید ----------
    function confirmAdd(place) {
        return new Promise(function (resolve) {
            if (typeof bootstrap === "undefined") {
                resolve(window.confirm("«" + place.name + "» به نقاط مسیر اضافه شود؟"));
                return;
            }

            let modalEl = $("addSuggestedModal");
            if (!modalEl) {
                modalEl = document.createElement("div");
                modalEl.id = "addSuggestedModal";
                modalEl.className = "modal fade";
                modalEl.tabIndex = -1;
                modalEl.setAttribute("dir", "rtl");
                modalEl.innerHTML =
                    '<div class="modal-dialog modal-dialog-centered"><div class="modal-content">' +
                    '<div class="modal-header"><h5 class="modal-title">افزودن به نقاط مسیر</h5>' +
                    '<button type="button" class="btn-close ms-0 me-auto" data-bs-dismiss="modal" aria-label="بستن"></button></div>' +
                    '<div class="modal-body">آیا «<strong class="js-place"></strong>» به نقاط مسیر سفر اضافه شود؟</div>' +
                    '<div class="modal-footer">' +
                    '<button type="button" class="btn btn-primary js-yes">بله، اضافه کن</button>' +
                    '<button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">انصراف</button>' +
                    '</div></div></div>';
                document.body.appendChild(modalEl);
            }

            modalEl.querySelector(".js-place").textContent = place.name;
            const modal = bootstrap.Modal.getOrCreateInstance(modalEl);
            let answer = false;

            modalEl.querySelector(".js-yes").onclick = function () {
                answer = true;
                modal.hide();
            };
            modalEl.addEventListener("hidden.bs.modal", () => resolve(answer), { once: true });
            modal.show();
        });
    }

    // ---------- درج نقطه جدید در خط زمانی (بدون reload) ----------
    function createPointElement(np) {
        const wrap = document.createElement("div");
        wrap.className = "position-relative mb-4";
        wrap.setAttribute("data-stop-key", "point-" + np.id);

        const dot = document.createElement("span");
        dot.className = "position-absolute rounded-circle bg-primary";
        dot.style.cssText =
            "width:15px;height:15px;right:-34px;top:5px;border:3px solid white;box-shadow:0 0 0 2px #0d6efd;";

        const card = document.createElement("div");
        card.className = "border rounded-3 p-3";

        const row = document.createElement("div");
        row.className = "d-flex justify-content-between align-items-start flex-wrap gap-2";

        const left = document.createElement("div");
        const title = document.createElement("h5");
        title.className = "mb-2 js-title";
        title.dataset.name = np.name;
        title.textContent = np.name;
        const date = document.createElement("div");
        date.className = "text-muted small mb-1";
        date.textContent = np.date;
        const km = document.createElement("div");
        km.className = "small text-success mb-2 js-km";
        left.append(title, date, km);

        const badge = document.createElement("span");
        badge.className = "badge bg-success";
        badge.textContent = "دارای مختصات نقشه";
        row.append(left, badge);
        card.appendChild(row);

        if (np.description) {
            const desc = document.createElement("p");
            desc.className = "mb-2";
            desc.textContent = np.description;
            card.appendChild(desc);
        }

        const link = document.createElement("a");
        link.href = "https://www.google.com/maps?q=" + np.latitude + "," + np.longitude;
        link.target = "_blank";
        link.rel = "noopener noreferrer";
        link.className = "btn btn-sm btn-outline-primary";
        link.textContent = "مشاهده روی نقشه";
        card.appendChild(link);

        const token = document.querySelector(
            '#addSuggestedTokenForm input[name="__RequestVerificationToken"]');
        const form = document.createElement("form");
        form.method = "post";
        form.action = cfg.deleteUrl;
        form.className = "d-inline";
        form.addEventListener("submit", function (e) {
            if (!window.confirm("آیا از حذف این نقطه مسیر مطمئن هستی؟")) e.preventDefault();
        });
        const addHidden = function (name, value) {
            const i = document.createElement("input");
            i.type = "hidden";
            i.name = name;
            i.value = value;
            form.appendChild(i);
        };
        addHidden("id", String(np.id));
        addHidden("tripId", String(cfg.tripId));
        if (token) addHidden("__RequestVerificationToken", token.value);
        const del = document.createElement("button");
        del.type = "submit";
        del.className = "btn btn-sm btn-outline-danger ms-1";
        del.textContent = "حذف نقطه";
        form.appendChild(del);
        card.appendChild(form);

        wrap.append(dot, card);
        return wrap;
    }

    // نقاط را در DOM طبق ترتیب سرور می‌چیند و شماره‌ها را اصلاح می‌کند.
    function reorderTimeline(orderedIds) {
        const destEl = document.querySelector('[data-stop-key="destination"]');
        const parent = destEl ? destEl.parentNode : $("timelineStops");
        if (!parent) return;

        orderedIds.forEach(function (id, i) {
            const el = document.querySelector('[data-stop-key="point-' + id + '"]');
            if (!el) return;
            parent.insertBefore(el, destEl || null);
            const title = el.querySelector(".js-title");
            if (title) title.textContent = (i + 1) + ". " + (title.dataset.name || "");
        });
    }

    async function onPointAdded(place, result) {
        const np = {
            kind: "point", id: result.id, name: place.name.slice(0, 150),
            description: place.type, date: result.date || "",
            latitude: place.lat, longitude: place.lon
        };

        pointMap.set(np.id, np);
        addStopMarker(np);

        const empty = $("noPointsMessage");
        if (empty) empty.remove();

        const destEl = document.querySelector('[data-stop-key="destination"]');
        const parent = destEl ? destEl.parentNode : $("timelineStops");
        if (parent) parent.insertBefore(createPointElement(np), destEl || null);

        const ids = Array.isArray(result.orderedIds) ? result.orderedIds : [];
        if (ids.length) {
            reorderTimeline(ids);
            pointOrder = ids.filter(id => pointMap.has(id));
        } else {
            pointOrder.push(np.id);
        }
        rebuildStops();

        // فقط مسیر دوباره محاسبه می‌شود؛ پیشنهادها دوباره از اینترنت گرفته نمی‌شوند.
        await buildRoute(false);
    }

    // ---------- پیشنهادهای بین‌راهی ----------
    const timelineBox = $("timelineAttractions");
    let cumulativeStops = []; // کیلومتر تجمعی هر توقف از مبدأ (روی جاده)
    const addedPlaceIds = new Set();
    let refreshSuggestion = null;

    function setBox(text, cls) {
        timelineBox.replaceChildren();
        const p = document.createElement("p");
        p.className = cls || "text-muted small";
        p.textContent = text;
        timelineBox.appendChild(p);
    }

    // کادر پیشنهاد را قبل از اولین توقفی می‌گذارد که از آن مکان دورتر است.
    function moveBoxBefore(routeKm) {
        for (let i = 1; i < stops.length; i++) {
            if (cumulativeStops[i] > routeKm || i === stops.length - 1) {
                const el = stopElement(stops[i]);
                if (el && el.parentNode) el.parentNode.insertBefore(timelineBox, el);
                return;
            }
        }
    }

    async function fetchOverpass(query) {
        const endpoints = [
            "https://overpass-api.de/api/interpreter",
            "https://overpass.kumi.systems/api/interpreter"
        ];
        let lastError;
        for (const endpoint of endpoints) {
            try {
                const response = await fetch(endpoint, {
                    method: "POST",
                    headers: { "Content-Type": "application/x-www-form-urlencoded;charset=UTF-8" },
                    body: "data=" + encodeURIComponent(query)
                });
                if (!response.ok) throw new Error("Overpass HTTP " + response.status);
                return await response.json();
            } catch (err) {
                lastError = err;
            }
        }
        throw lastError;
    }

    function classify(tags) {
        if (tags.tourism === "museum") return "موزه";
        if (tags.tourism === "viewpoint") return "نقطه چشم‌انداز";
        if (tags.tourism === "zoo") return "باغ‌وحش";
        if (tags.tourism === "attraction") return "جاذبه گردشگری";
        if (tags.historic) return "مکان تاریخی";
        if (tags.leisure === "park") return "پارک";
        return "مکان دیدنی";
    }

    async function loadSuggestions(road, retry = true) {
        setBox("در حال پیدا کردن پیشنهادهای بین راه...");

        try {
            const cum = [0];
            for (let i = 1; i < road.length; i++) {
                cum.push(cum[i - 1] + haversineKm(road[i - 1], road[i]));
            }
            const totalKm = cum[cum.length - 1] || 0;

            const sampleCount = Math.min(18, road.length);
            const samples = [];
            for (let i = 0; i < sampleCount; i++) {
                samples.push(road[Math.round(i * (road.length - 1) / Math.max(1, sampleCount - 1))]);
            }

            const clauses = samples.map(function (p) {
                const lat = p[0].toFixed(6), lon = p[1].toFixed(6);
                return `nwr(around:1800,${lat},${lon})["tourism"~"^(attraction|museum|viewpoint|artwork|zoo|theme_park)$"];` +
                    `nwr(around:1800,${lat},${lon})["historic"];` +
                    `nwr(around:1800,${lat},${lon})["leisure"="park"];`;
            }).join("\n");

            const data = await fetchOverpass(
                `[out:json][timeout:35];\n(\n${clauses}\n);\nout center tags;`);

            const seen = new Set();
            const places = [];
            (data.elements || []).forEach(function (el) {
                const tags = el.tags || {};
                const name = tags["name:fa"] || tags.name || tags["name:en"];
                const lat = el.lat ?? el.center?.lat;
                const lon = el.lon ?? el.center?.lon;
                if (!name || lat == null || lon == null) return;
                const id = el.type + "-" + el.id;
                if (seen.has(id)) return;
                seen.add(id);
                places.push({ id, name, lat: Number(lat), lon: Number(lon), type: classify(tags) });
            });

            places.forEach(function (place) {
                let best = 0, bestDist = Infinity;
                road.forEach(function (c, i) {
                    const d = haversineKm([place.lat, place.lon], c);
                    if (d < bestDist) { bestDist = d; best = i; }
                });
                place.routeKm = cum[best];
                place.distanceFromRoadKm = bestDist;
            });

            const candidates = places
                .filter(p => p.distanceFromRoadKm <= 2.5)
                .filter(p => !stops.some(s =>
                    haversineKm([s.latitude, s.longitude], [p.lat, p.lon]) < 0.3))
                .sort((a, b) => a.routeKm - b.routeKm);

            if (!candidates.length) {
                setBox("مکان دیدنی مناسبی در فاصله نزدیک مسیر پیدا نشد.");
                return;
            }

            renderSuggestion(candidates, totalKm);
        } catch (error) {
            console.error("Attractions error:", error);
            if (retry) {
                setBox("پیشنهادها موقتاً دریافت نشدند؛ چند لحظه دیگر دوباره تلاش می‌کنیم...", "text-warning small");
                setTimeout(() => loadSuggestions(road, false), 1800);
            } else {
                setBox("دریافت پیشنهادها ناموفق بود. صفحه را دوباره بارگذاری کن.", "text-warning small");
            }
        }
    }

    function renderSuggestion(candidates, totalKm) {
        const n = candidates.length;
        let index = 0;
        candidates.forEach(function (c, i) {
            if (Math.abs(c.routeKm - totalKm / 2) <
                Math.abs(candidates[index].routeKm - totalKm / 2)) index = i;
        });

        timelineBox.replaceChildren();

        const heading = document.createElement("div");
        heading.className = "small text-muted mb-2";
        heading.textContent = "پیشنهاد توقف در طول مسیر";

        const card = document.createElement("div");
        card.className = "border border-success rounded-3 p-3";

        const distanceLabel = document.createElement("div");
        distanceLabel.className = "small text-success mb-2";
        const nameEl = document.createElement("h6");
        nameEl.className = "mb-1";
        const typeEl = document.createElement("div");
        typeEl.className = "text-muted small mb-3";

        const actions = document.createElement("div");
        actions.className = "d-flex flex-wrap gap-2";

        const nextBtn = document.createElement("button");
        nextBtn.type = "button";
        nextBtn.className = "btn btn-outline-success btn-sm";
        nextBtn.textContent = "تعویض پیشنهاد";

        const prevBtn = document.createElement("button");
        prevBtn.type = "button";
        prevBtn.className = "btn btn-outline-secondary btn-sm";
        prevBtn.textContent = "پیشنهاد قبلی";

        const addBtn = document.createElement("button");
        addBtn.type = "button";
        addBtn.className = "btn btn-outline-primary btn-sm";

        nextBtn.disabled = prevBtn.disabled = n < 2;

        function show() {
            const p = candidates[index];
            distanceLabel.textContent =
                "حدود " + fa(Math.max(0, p.routeKm)) + " کیلومتر از مبدأ · " +
                fa(Math.max(0, totalKm - p.routeKm)) + " کیلومتر تا مقصد";
            nameEl.textContent = p.name;
            typeEl.textContent = p.type + " · فاصله از مسیر: " +
                fa(p.distanceFromRoadKm) + " کیلومتر";

            const added = addedPlaceIds.has(p.id);
            addBtn.disabled = added;
            addBtn.textContent = added ? "اضافه شده ✓" : "افزودن به نقاط مسیر";

            moveBoxBefore(p.routeKm);
        }
        refreshSuggestion = show;

        nextBtn.addEventListener("click", () => { index = (index + 1) % n; show(); });
        prevBtn.addEventListener("click", () => { index = (index - 1 + n) % n; show(); });

        addBtn.addEventListener("click", async function () {
            const place = candidates[index];

            const confirmed = await confirmAdd(place);
            if (!confirmed) return;

            addBtn.disabled = true;
            addBtn.textContent = "در حال افزودن...";

            try {
                const token = document.querySelector(
                    '#addSuggestedTokenForm input[name="__RequestVerificationToken"]');
                if (!token) throw new Error("توکن امنیتی فرم پیدا نشد.");

                const body = new URLSearchParams({
                    __RequestVerificationToken: token.value,
                    tripId: String(cfg.tripId),
                    name: place.name.slice(0, 150),
                    latitude: String(place.lat),
                    longitude: String(place.lon),
                    description: place.type
                });

                const response = await fetch(cfg.addSuggestedUrl, {
                    method: "POST",
                    headers: {
                        "Content-Type": "application/x-www-form-urlencoded; charset=UTF-8",
                        "X-Requested-With": "XMLHttpRequest"
                    },
                    body: body.toString(),
                    credentials: "same-origin"
                });

                let result = {};
                try { result = await response.json(); } catch (_) { }

                if (response.ok && result.success) {
                    addedPlaceIds.add(place.id);
                    await onPointAdded(place, result);
                    return;
                }

                if (response.status === 409) {
                    addedPlaceIds.add(place.id);
                    alert(result.message || "این مکان قبلاً به نقاط سفر اضافه شده است.");
                } else if (response.status === 401 || response.status === 403) {
                    alert("اجازه افزودن نقطه به این سفر را نداری. صفحه را تازه‌سازی کن.");
                } else {
                    alert(result.message || "افزودن مکان به نقاط مسیر انجام نشد.");
                }
            } catch (error) {
                console.error("Add suggested place failed:", error);
                alert("افزودن مکان انجام نشد. اتصال را بررسی کن و دوباره تلاش کن.");
            } finally {
                show();
            }
        });

        actions.append(nextBtn, prevBtn, addBtn);
        card.append(distanceLabel, nameEl, typeEl, actions);
        timelineBox.append(heading, card);
        show();
    }

    // ---------- محاسبه مسیر و خلاصه ----------
    let routeLine = null;

    async function buildRoute(loadSuggestionsAfter) {
        const summary = $("routeSummary");
        const distanceEl = $("routeDistance");
        const durationEl = $("routeDuration");
        const legsBox = $("routeLegs");
        if (!summary) return;

        summary.style.display = "block";

        if (!origin || !destination) {
            distanceEl.textContent = durationEl.textContent = "—";
            legsBox.textContent =
                "برای محاسبه مسیر، مبدأ و مقصد سفر باید روی نقشه مشخص باشند.";
            return;
        }

        distanceEl.textContent = durationEl.textContent = "در حال محاسبه...";
        legsBox.textContent = "";

        try {
            const coords = stops.map(s => s.longitude + "," + s.latitude).join(";");
            const response = await fetch(
                "https://router.project-osrm.org/route/v1/driving/" + coords +
                "?overview=full&geometries=geojson&steps=false");
            if (!response.ok) throw new Error("دریافت مسیر جاده‌ای ناموفق بود.");

            const data = await response.json();
            if (data.code !== "Ok" || !data.routes || !data.routes.length) {
                throw new Error("مسیر جاده‌ای پیدا نشد.");
            }

            const route = data.routes[0];
            distanceEl.textContent = formatDistance(route.distance);
            durationEl.textContent = formatDuration(route.duration);

            // کیلومتر تجمعی هر توقف
            const legs = route.legs || [];
            cumulativeStops = [0];
            let sum = 0;
            legs.forEach(function (leg) {
                sum += leg.distance / 1000;
                cumulativeStops.push(sum);
            });

            if (legs.length === stops.length - 1) {
                stops.forEach(function (s, i) {
                    if (i === 0) return;
                    const el = stopElement(s);
                    const label = el && el.querySelector(".js-km");
                    if (label) label.textContent = "حدود " + fa(cumulativeStops[i]) + " کیلومتر از مبدأ";
                });

                legs.forEach(function (leg, i) {
                    const card = document.createElement("div");
                    card.className = "border rounded-3 p-3 mb-2 bg-white";

                    const title = document.createElement("div");
                    title.className = "fw-bold mb-2";
                    title.textContent = (i + 1) + ". از " + stops[i].name + " به " + stops[i + 1].name;

                    const details = document.createElement("div");
                    details.className = "d-flex flex-wrap gap-4";
                    const d1 = document.createElement("span");
                    d1.textContent = "مسافت: " + formatDistance(leg.distance);
                    const d2 = document.createElement("span");
                    d2.textContent = "زمان رانندگی: " + formatDuration(leg.duration);

                    details.append(d1, d2);
                    card.append(title, details);
                    legsBox.appendChild(card);
                });
            } else {
                legsBox.textContent = "جزئیات بخش‌های مسیر در دسترس نیست.";
            }

            const road = route.geometry.coordinates.map(c => [c[1], c[0]]);
            if (routeLine) map.removeLayer(routeLine);
            routeLine = L.polyline(road, { color: "#0d6efd", weight: 5, opacity: 0.85 }).addTo(map);
            map.fitBounds(road, { padding: [30, 30], maxZoom: 13 });

            if (loadSuggestionsAfter) {
                if (road.length >= 2 && legs.length === stops.length - 1) {
                    loadSuggestions(road);
                } else {
                    setBox("پیشنهاد بین‌راهی در دسترس نیست.");
                }
            } else if (refreshSuggestion) {
                // فقط جای کادر پیشنهاد در خط زمانی به‌روز می‌شود.
                refreshSuggestion();
            }
        } catch (error) {
            console.error("Route error:", error);
            distanceEl.textContent = durationEl.textContent = "در دسترس نیست";
            legsBox.textContent =
                error.message || "محاسبه مسیر ناموفق بود. اتصال اینترنت را بررسی کن.";
            if (loadSuggestionsAfter) {
                setBox("پیشنهاد بین‌راهی بدون محاسبه مسیر در دسترس نیست.");
            }
        }
    }

    buildRoute(true);
})();