// author: Andre Di Lascio
// Post photo carousels (Views/Shared/_PhotoCarousel.cshtml): one photo at a time.
// The track scrolls sideways with snap points, so swiping works on its own; the arrows scroll it
// by one photo, and the "2 / 5" counter and arrow states follow the scroll position.
// Uses document-level listeners, so carousels added later (infinite scroll, the post modal) work too.
(() => {
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)");

    function slideWidth(track) {
        return track.getBoundingClientRect().width || 1;
    }

    function currentIndex(track) {
        return Math.round(track.scrollLeft / slideWidth(track));
    }

    // Where the track has to scroll to so that photo `index` fills the frame.
    function offsetOf(track, index) {
        const slide = track.children[index];
        return track.scrollLeft + slide.getBoundingClientRect().left - track.getBoundingClientRect().left;
    }

    function update(carousel) {
        const track = carousel?.querySelector("[data-carousel-track]");
        if (!track) return;
        const count = track.children.length;
        // While an arrow's scroll is still moving, show where it is heading.
        const index = track.dataset.target !== undefined ? Number(track.dataset.target) : currentIndex(track);
        const label = carousel.querySelector("[data-carousel-index]");
        if (label) label.textContent = String(index + 1);
        const prev = carousel.querySelector("[data-carousel-prev]");
        const next = carousel.querySelector("[data-carousel-next]");
        if (prev) prev.disabled = index <= 0;
        if (next) next.disabled = index >= count - 1;
    }

    function finish(track) {
        clearTimeout(track._carouselTimer);
        delete track.dataset.target;
        update(track.closest("[data-carousel]"));
    }

    function go(carousel, step) {
        const track = carousel.querySelector("[data-carousel-track]");
        const count = track.children.length;
        // Quick clicks count from where the last click is heading, so each one moves exactly one photo.
        const from = track.dataset.target !== undefined ? Number(track.dataset.target) : currentIndex(track);
        const index = Math.min(count - 1, Math.max(0, from + step));
        const left = offsetOf(track, index);
        track.dataset.target = String(index);
        update(carousel);
        track.scrollTo({ left, behavior: reduceMotion.matches ? "auto" : "smooth" });

        // Settle once the scroll is done. Some browsers drop smooth scrolls (for example in a background tab),
        // so after a moment jump straight there if it hasn't arrived.
        clearTimeout(track._carouselTimer);
        track._carouselTimer = setTimeout(() => {
            if (Math.abs(track.scrollLeft - left) > 2) track.scrollTo({ left, behavior: "auto" });
            finish(track);
        }, 600);
    }

    document.addEventListener("click", (event) => {
        const arrow = event.target.closest("[data-carousel-prev], [data-carousel-next]");
        if (!arrow) return;
        // Keep the click from also opening the post (post cards open on click).
        event.preventDefault();
        event.stopPropagation();
        go(arrow.closest("[data-carousel]"), arrow.hasAttribute("data-carousel-next") ? 1 : -1);
    }, true);

    // Scroll events don't bubble, so listen in the capture phase.
    document.addEventListener("scroll", (event) => {
        const track = event.target;
        if (!(track instanceof Element) || !track.matches("[data-carousel-track]")) return;
        update(track.closest("[data-carousel]"));
    }, true);

    // A swipe takes over from any arrow scroll still in progress.
    document.addEventListener("pointerdown", (event) => {
        const track = event.target.closest?.("[data-carousel-track]");
        if (track && track.dataset.target !== undefined) finish(track);
    });

    // Left/Right arrow keys when focus is on the carousel's arrows.
    document.addEventListener("keydown", (event) => {
        if (event.key !== "ArrowLeft" && event.key !== "ArrowRight") return;
        const carousel = event.target.closest?.("[data-carousel]");
        if (!carousel) return;
        event.preventDefault();
        go(carousel, event.key === "ArrowRight" ? 1 : -1);
    });
})();
