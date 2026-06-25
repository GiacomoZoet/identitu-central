<template>
  <div class="range">
    <label class="field">
      <span>Desde</span>
      <input class="input" type="date" :value="from" @input="emitFrom" />
    </label>
    <label class="field">
      <span>Hasta</span>
      <input class="input" type="date" :value="to" @input="emitTo" />
    </label>
  </div>
</template>

<script setup lang="ts">
defineProps<{ from: string; to: string }>()
const emit = defineEmits<{ 'update:from': [string]; 'update:to': [string] }>()
const emitFrom = (e: Event) => emit('update:from', (e.target as HTMLInputElement).value)
const emitTo = (e: Event) => emit('update:to', (e.target as HTMLInputElement).value)
</script>

<style scoped>
.range { display: flex; gap: var(--space-4); }
</style>
