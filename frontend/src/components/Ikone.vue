<script setup>
/// Linienikone aus Lucide (ISC), dekorativ: Bildschirmleser lesen den Text daneben. Mit «gefuellt» ist die Fläche
/// ausgefüllt, zum Beispiel für vergebene Sterne.
import { computed } from 'vue';
import { ikonen } from './ikonen';

const props = defineProps({
  name: { type: String, required: true },
  groesse: { type: Number, default: 20 },
  gefuellt: { type: Boolean, default: false }
});

const elemente = computed(() => ikonen[props.name] ?? []);
</script>

<template>
  <svg
    xmlns="http://www.w3.org/2000/svg"
    :width="groesse"
    :height="groesse"
    viewBox="0 0 24 24"
    :fill="gefuellt ? 'currentColor' : 'none'"
    stroke="currentColor"
    stroke-width="2"
    stroke-linecap="round"
    stroke-linejoin="round"
    aria-hidden="true"
    focusable="false"
    class="shrink-0"
  >
    <component :is="tag" v-for="([tag, attribute], index) in elemente" :key="index" v-bind="attribute" />
  </svg>
</template>
