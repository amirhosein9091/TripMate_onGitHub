document.addEventListener("DOMContentLoaded", function () {
    const root = document.getElementById("locationPicker");
    if (!root || typeof L === "undefined") return;

    const $ = id => document.getElementById(id);
    const form = root.closest("form");

    const targets = {
        origin: {
            lat: $("OriginLatitude"), lng: $("OriginLongitude"), name: $("Origin"),
            status: $("originStatus"), color: "#0d6efd", title: "مبدأ", marker: null, seq: 0
        },
        destination: {
            lat: $("DestinationLatitude"), lng: $("DestinationLongitude"), name: $("Destination"),
            status: $("destinationStatus"), color: "#dc3545", title: "مقصد", marker: null, seq: 0
        }
    };

    const searchInput = $("placeSearch");
    const searchButton = $("placeSearchButton");
    const searchStatus = $("placeSearchStatus");
    const searchResults = $("placeSearchResults");
    const errorBox = $("locationError");

    const map = L.map("locationMap").setView([32.4, 53.7], 5);
    L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
        maxZoom: 19,
        attribution: "&copy; OpenStreetMap contributors"
    }).addTo(map);

    const FALLBACK_NAME = "مکان انتخاب‌شده روی نقشه";

    const activeKind = () =>
        document.querySelector('input[name="pickTarget"]:checked').value;

    const validCoord = (lat, lng) =>
        Number.isFinite(lat) && Number.isFinite(lng) &&
        Math.abs(lat) <= 90 && Math.abs(lng) <= 180;

    const hasCoords = kind => {
        const t = targets[kind];
        return t.lat.value.trim() !== "" && t.lng.value.trim() !== "" &&
            validCoord(Number(t.lat.value), Number(t.lng.value));
    };

    function nameFrom(place) {
        const a = place.address || {};
        return a.city || a.town || a.village || a.municipality ||
            a.county || a.state || place.name || place.display_name || "";
    }

    function updateStatus(kind) {
        const t = targets[kind];
        t.status.textContent =
            (t.name.value ? t.name.value + " | " : "") +
            "عرض: " + Number(t.lat.value).toFixed(6) +
            " | طول: " + Number(t.lng.value).toFixed(6);
    }

    function fitMap() {
        const layers = ["origin", "destination"]
            .map(k => targets[k].marker).filter(Boolean);
        if (layers.length === 2) {
            map.fitBounds(L.featureGroup(layers).getBounds().pad(0.3));
        } else if (layers.length === 1) {
            map.setView(layers[0].getLatLng(), 11);
        }
    }

    // name === undefined یعنی نام فعلی دست‌نخورده بماند.
    function setPoint(kind, lat, lng, name, fit = true) {
        const t = targets[kind];
        t.seq++; // درخواست‌های reverse قدیمی نادیده گرفته می‌شوند

        t.lat.value = lat.toFixed(7);
        t.lng.value = lng.toFixed(7);
        if (name !== undefined) t.name.value = String(name).slice(0, 150);

        if (t.marker) {
            t.marker.setLatLng([lat, lng]);
        } else {
            t.marker = L.circleMarker([lat, lng], {
                radius: 10, color: "#fff", weight: 3,
                fillColor: t.color, fillOpacity: 1
            }).addTo(map).bindTooltip(t.title, { permanent: true, direction: "top" });
        }

        updateStatus(kind);
        errorBox.style.display = "none";
        if (fit) fitMap();
    }

    function advanceIfNeeded(kind) {
        if (kind === "origin" && !hasCoords("destination")) {
            $("pickDestination").checked = true;
            searchStatus.textContent = "مبدأ ثبت شد. حالا مقصد را مشخص کن.";
        }
    }

    async function reverseName(kind, lat, lng) {
        const t = targets[kind];
        const seq = ++t.seq;
        t.status.textContent = "در حال تشخیص نام مکان...";
        let name = "";
        try {
            const url = new URL("https://nominatim.openstreetmap.org/reverse");
            url.searchParams.set("format", "jsonv2");
            url.searchParams.set("lat", lat);
            url.searchParams.set("lon", lng);
            url.searchParams.set("accept-language", "fa");
            const response = await fetch(url.toString());
            if (!response.ok) throw new Error("reverse failed");
            name = nameFrom(await response.json());
        } catch (error) {
            console.error(error);
        }
        if (seq !== t.seq) return;
        t.name.value = (name || FALLBACK_NAME).slice(0, 150);
        updateStatus(kind);
    }

    map.on("click", function (event) {
        const kind = activeKind();
        const { lat, lng } = event.latlng;
        setPoint(kind, lat, lng, "", false);
        reverseName(kind, lat, lng);
        advanceIfNeeded(kind);
    });

    async function searchPlace() {
        const query = searchInput.value.trim();
        searchResults.replaceChildren();

        if (query.length < 2) {
            searchStatus.textContent = "نام مکان را وارد کن.";
            return;
        }

        searchButton.disabled = true;
        searchStatus.textContent = "در حال جست‌وجو...";

        try {
            const url = new URL("https://nominatim.openstreetmap.org/search");
            url.searchParams.set("q", query);
            url.searchParams.set("format", "jsonv2");
            url.searchParams.set("limit", "5");
            url.searchParams.set("addressdetails", "1");
            url.searchParams.set("accept-language", "fa");

            const response = await fetch(url.toString());
            if (!response.ok) throw new Error("search failed");
            const places = await response.json();

            if (!places.length) {
                searchStatus.textContent = "مکانی پیدا نشد؛ نام دیگری امتحان کن.";
                return;
            }

            searchStatus.textContent =
                "یکی از نتایج را برای «" +
                (activeKind() === "origin" ? "مبدأ" : "مقصد") + "» انتخاب کن:";

            places.forEach(function (place) {
                const button = document.createElement("button");
                button.type = "button";
                button.className = "list-group-item list-group-item-action text-end";
                button.textContent = place.display_name;

                button.addEventListener("click", function () {
                    const lat = Number(place.lat);
                    const lng = Number(place.lon);
                    if (!validCoord(lat, lng)) {
                        searchStatus.textContent = "مختصات این نتیجه معتبر نیست.";
                        return;
                    }
                    const kind = activeKind();
                    setPoint(kind, lat, lng, nameFrom(place) || FALLBACK_NAME);
                    searchResults.replaceChildren();
                    searchStatus.textContent = "ثبت شد.";
                    advanceIfNeeded(kind);
                });

                searchResults.appendChild(button);
            });
        } catch (error) {
            console.error(error);
            searchStatus.textContent =
                "جست‌وجو ناموفق بود. اتصال را بررسی کن یا مستقیم روی نقشه کلیک کن.";
        } finally {
            searchButton.disabled = false;
        }
    }

    searchButton.addEventListener("click", searchPlace);
    searchInput.addEventListener("keydown", function (event) {
        if (event.key === "Enter") {
            event.preventDefault();
            searchPlace();
        }
    });

    form.addEventListener("submit", function (event) {
        const missing = [];
        if (!hasCoords("origin")) missing.push("مبدأ");
        if (!hasCoords("destination")) missing.push("مقصد");
        if (missing.length) {
            event.preventDefault();
            errorBox.textContent =
                "برای ثبت سفر، " + missing.join(" و ") + " را روی نقشه انتخاب کن.";
            errorBox.style.display = "block";
            $("locationMap").scrollIntoView({ behavior: "smooth", block: "center" });
        }
    });

    // مقادیر قبلی (ویرایش، یا بازگشت فرم با خطا)
    ["origin", "destination"].forEach(function (kind) {
        if (hasCoords(kind)) {
            const t = targets[kind];
            setPoint(kind, Number(t.lat.value), Number(t.lng.value), undefined, false);
        }
    });
    fitMap();

    if (hasCoords("origin") && !hasCoords("destination")) {
        $("pickDestination").checked = true;
        searchStatus.textContent = "مختصات مقصد ثبت نشده؛ مقصد را روی نقشه انتخاب کن.";
    }

    setTimeout(() => map.invalidateSize(), 200);
});