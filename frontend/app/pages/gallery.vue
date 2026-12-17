<script setup lang="ts">
// The selected academy's photo gallery (photos listed in utils/academyContent.ts). Signed-in users
// only (the global auth middleware covers every page but login/register), because most photos show
// the academy's young players.
const { current: academy, content } = useAcademy();
const photos = computed(() => content.value.gallery ?? []);
const openIndex = ref<number | null>(null);
const current = computed(() => (openIndex.value === null ? null : photos.value[openIndex.value]));

function open(index: number) {
  openIndex.value = index;
}

function close() {
  openIndex.value = null;
}

function step(delta: number) {
  if (openIndex.value === null) {
    return;
  }
  openIndex.value = (openIndex.value + delta + photos.value.length) % photos.value.length;
}

function onKey(event: KeyboardEvent) {
  if (openIndex.value === null) {
    return;
  }
  if (event.key === 'Escape') close();
  else if (event.key === 'ArrowRight') step(1);
  else if (event.key === 'ArrowLeft') step(-1);
}

onMounted(() => window.addEventListener('keydown', onKey));
onBeforeUnmount(() => window.removeEventListener('keydown', onKey));

useHead({ title: () => `Gallery · ${academy.value?.name ?? 'Grassroots Football'}` });
</script>

<template>
  <div>
    <section class="page-header">
      <div>
        <p class="eyebrow">{{ academy?.name ?? 'Academy' }}</p>
        <h1>Gallery</h1>
        <p v-if="photos.length" class="summary">{{ photos.length }} photos from the academy. Select a photo to see it full size.</p>
        <p v-else class="summary">This academy has no photos yet.</p>
      </div>
      <NuxtLink to="/academy" class="secondary-action">Academy page</NuxtLink>
    </section>

    <div class="masonry">
      <button
        v-for="(photo, index) in photos"
        :key="photo.src"
        type="button"
        class="tile"
        :aria-label="`Open photo ${index + 1} of ${photos.length}`"
        @click="open(index)"
      >
        <img :src="photo.src" :width="photo.width" :height="photo.height" alt="" loading="lazy" decoding="async">
      </button>
    </div>

    <div
      v-if="current"
      class="viewer"
      role="dialog"
      aria-modal="true"
      :aria-label="`Photo ${openIndex! + 1} of ${photos.length}`"
      @click.self="close"
    >
      <button type="button" class="viewer-close" aria-label="Close" @click="close">✕</button>
      <button type="button" class="viewer-nav prev" aria-label="Previous photo" @click="step(-1)">‹</button>
      <img :src="current.src" :width="current.width" :height="current.height" alt="">
      <button type="button" class="viewer-nav next" aria-label="Next photo" @click="step(1)">›</button>
      <p class="viewer-count">{{ openIndex! + 1 }} / {{ photos.length }}</p>
    </div>
  </div>
</template>

<style scoped>
.page-header {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: 1rem;
  margin-bottom: 1.5rem;
}

.eyebrow {
  margin: 0 0 0.65rem;
  color: var(--brand-light);
  font-size: 0.8rem;
  font-weight: 700;
  letter-spacing: 0.12em;
  text-transform: uppercase;
}

h1 {
  margin: 0;
  color: #f8fafc;
  font-size: clamp(2rem, 5vw, 3rem);
}

.summary {
  margin: 0.5rem 0 0;
  color: #94a3b8;
}

.secondary-action {
  display: inline-flex;
  padding: 0.7rem 1rem;
  border-radius: 0.8rem;
  background: rgba(148, 163, 184, 0.08);
  color: #e2e8f0;
  font-weight: 600;
  text-decoration: none;
  white-space: nowrap;
}

/* Columns keep each photo's own shape: posters stay whole, nothing is cropped. */
.masonry {
  columns: 4 240px;
  column-gap: 0.85rem;
}

.tile {
  display: block;
  width: 100%;
  margin: 0 0 0.85rem;
  padding: 0;
  overflow: hidden;
  border: 1px solid rgba(var(--brand-rgb), 0.25);
  border-radius: 0.8rem;
  background: rgba(15, 23, 42, 0.6);
  break-inside: avoid;
  cursor: zoom-in;
}

.tile img {
  display: block;
  width: 100%;
  height: auto;
  transition: transform 0.2s ease;
}

.tile:hover img {
  transform: scale(1.03);
}

.tile:focus-visible {
  outline: 2px solid var(--brand);
  outline-offset: 2px;
}

.viewer {
  position: fixed;
  inset: 0;
  z-index: 100;
  display: grid;
  place-items: center;
  padding: 3rem 4rem;
  background: rgba(2, 8, 23, 0.94);
}

.viewer img {
  max-width: 100%;
  max-height: calc(100vh - 6rem);
  width: auto;
  height: auto;
  border-radius: 0.6rem;
  box-shadow: 0 20px 60px rgba(0, 0, 0, 0.6);
}

.viewer-close,
.viewer-nav {
  position: absolute;
  border: 0;
  border-radius: 9999px;
  background: rgba(var(--brand-rgb), 0.2);
  color: #f8fafc;
  cursor: pointer;
}

.viewer-close {
  top: 1rem;
  right: 1rem;
  width: 2.5rem;
  height: 2.5rem;
  font-size: 1.1rem;
}

.viewer-nav {
  top: 50%;
  width: 3rem;
  height: 3rem;
  transform: translateY(-50%);
  font-size: 2rem;
  line-height: 1;
}

.viewer-nav.prev { left: 1rem; }
.viewer-nav.next { right: 1rem; }

.viewer-close:hover,
.viewer-nav:hover {
  background: rgba(var(--brand-rgb), 0.45);
}

.viewer-count {
  position: absolute;
  bottom: 0.75rem;
  margin: 0;
  color: var(--brand-light);
  font-size: 0.9rem;
}

@media (max-width: 640px) {
  .page-header {
    flex-direction: column;
    align-items: flex-start;
  }

  .viewer {
    padding: 3rem 0.5rem;
  }

  .viewer-nav {
    top: auto;
    bottom: 0.5rem;
    transform: none;
  }
}
</style>
