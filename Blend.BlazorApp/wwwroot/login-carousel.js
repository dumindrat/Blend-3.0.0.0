const mounted = new WeakMap();

export function mountCarousel(carousel) {
    if (!carousel || mounted.has(carousel)) return;
    const controller = new AbortController();
    const signal = controller.signal;
    let disposed = false;
    const image = carousel.querySelector("[data-carousel-image]");
    const credit = carousel.querySelector("[data-carousel-credit]");
    const creator = carousel.querySelector("[data-carousel-creator]");
    const license = carousel.querySelector("[data-carousel-license]");
    const controls = carousel.querySelector("[data-carousel-controls]");
    const pauseButton = carousel.querySelector("[data-carousel-pause]");
    const status = carousel.querySelector("[data-carousel-status]");
    const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
    let slides = [];
    let index = 0;
    let timer;
    let paused = reducedMotion.matches;
    let loadNumber = 0;

    const showStatus = text => { status.textContent = text; };
    const safeUrl = (value, hosts) => {
        try {
            const url = new URL(value);
            return url.protocol === "https:" && hosts.includes(url.hostname) ? url.href : null;
        } catch { return null; }
    };
    const textFromHtml = value => new DOMParser().parseFromString(value, "text/html").body.textContent.trim();
    const schedule = () => {
        clearInterval(timer);
        pauseButton.textContent = paused ? "Play" : "Pause";
        pauseButton.setAttribute("aria-label", paused ? "Play image carousel" : "Pause image carousel");
        if (!paused && slides.length > 1) timer = setInterval(() => show(index + 1), 7000);
    };
    const show = next => {
        if (!slides.length) return;
        index = (next + slides.length) % slides.length;
        const slide = slides[index];
        const request = ++loadNumber;
        const preload = new Image();
        preload.referrerPolicy = "no-referrer";
        preload.onload = () => {
            if (disposed || request !== loadNumber) return;
            image.src = slide.url;
            image.alt = carousel.hasAttribute("data-carousel-decorative") ? "" : slide.title;
            credit.href = slide.page;
            credit.textContent = slide.title;
            creator.textContent = slide.artist;
            license.href = slide.licenseUrl;
            license.textContent = slide.license;
            carousel.classList.add("has-photo");
            showStatus(`Photo ${index + 1} of ${slides.length}`);
        };
        preload.onerror = () => {
            if (disposed || request !== loadNumber) return;
            console.error("Unable to load carousel image", slide.url);
            slides.splice(index, 1);
            if (!slides.length) {
                carousel.classList.remove("has-photo");
                controls.hidden = true;
                clearInterval(timer);
                showStatus("Tea photos are currently unavailable.");
                return;
            }
            show(index % slides.length);
            schedule();
        };
        preload.src = slide.url;
    };
    carousel.querySelector("[data-carousel-previous]").addEventListener("click", () => { show(index - 1); schedule(); }, { signal });
    carousel.querySelector("[data-carousel-next]").addEventListener("click", () => { show(index + 1); schedule(); }, { signal });
    pauseButton.addEventListener("click", () => { paused = !paused; schedule(); }, { signal });
    reducedMotion.addEventListener("change", event => { if (event.matches) { paused = true; schedule(); } }, { signal });
    mounted.set(carousel, () => { disposed = true; clearInterval(timer); controller.abort(); });
    const url = new URL("https://commons.wikimedia.org/w/api.php");
    for (const [key, value] of Object.entries({ action: "query", generator: "search", gsrsearch: "tea plantation filetype:bitmap", gsrnamespace: "6", gsrlimit: "30", prop: "imageinfo", iiprop: "url|mime|extmetadata", iiurlwidth: "900", format: "json", origin: "*" })) url.searchParams.set(key, value);
    fetch(url, { credentials: "omit", referrerPolicy: "no-referrer", signal })
        .then(response => { if (!response.ok) throw new Error(`Image lookup failed (${response.status})`); return response.json(); })
        .then(data => {
            slides = Object.values(data.query?.pages ?? {}).map(page => {
                const info = page.imageinfo?.[0];
                const metadata = info?.extmetadata;
                const name = metadata?.LicenseShortName?.value;
                const artist = metadata?.Artist?.value;
                const imageUrl = safeUrl(info?.thumburl, ["upload.wikimedia.org", "thumb.wikimedia.org"]);
                const pageUrl = safeUrl(info?.descriptionurl, ["commons.wikimedia.org"]);
                const licenseUrl = safeUrl(metadata?.LicenseUrl?.value, ["creativecommons.org"]);
                if (carousel.hasAttribute("data-carousel-decorative") && info?.mime !== "image/jpeg") return null;
                if (!imageUrl || !pageUrl || !licenseUrl || !artist || !/^CC BY(?:-SA)? [34]\.0$/.test(name ?? "")) return null;
                return { url: imageUrl, page: pageUrl, licenseUrl, license: name, artist: textFromHtml(artist), title: page.title.replace(/^File:/, "") };
            }).filter(slide => slide && slide.artist);
            for (let i = slides.length - 1; i > 0; i--) {
                const j = Math.floor(Math.random() * (i + 1));
                [slides[i], slides[j]] = [slides[j], slides[i]];
            }
            slides = slides.slice(0, carousel.hasAttribute("data-carousel-decorative") ? 4 : 8);
            if (!slides.length) throw new Error("No appropriately licensed tea photos found.");
            if (disposed) return;
            controls.hidden = slides.length < 2;
            show(0);
            schedule();
        })
        .catch(error => { if (!disposed) { console.error("Carousel unavailable", error); showStatus("Tea photos are currently unavailable."); } });
}

export function disposeCarousel(carousel) {
    const dispose = mounted.get(carousel);
    if (dispose) { dispose(); mounted.delete(carousel); }
}

mountCarousel(document.querySelector("[data-login-carousel]"));
