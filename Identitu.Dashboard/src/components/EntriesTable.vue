<template>
  <table class="data-table">
    <thead>
      <tr>
        <th>When</th>
        <th>Code</th>
        <th>Name</th>
        <th>Sala</th>
        <th>Type</th>
      </tr>
    </thead>
    <tbody>
      <tr v-for="e in items" :key="e.id">
        <td class="muted">{{ new Date(e.fecha).toLocaleString() }}</td>
        <td class="muted">{{ e.code }}</td>
        <td>{{ e.name }} {{ e.surname }}</td>
        <td>{{ e.sala }}</td>
        <td><span class="badge">{{ e.tipo }}</span></td>
      </tr>
      <tr v-if="!items.length">
        <td colspan="5" class="empty-state">
          {{ loading ? 'Loading entries…' : 'No entries for this range.' }}
        </td>
      </tr>
    </tbody>
  </table>
</template>

<script setup lang="ts">
export interface Entry {
  id: number; fecha: string; code: string; name: string;
  surname: string; sala: string; tipoDocumento: string; tipo: string;
}
defineProps<{ items: Entry[]; loading?: boolean }>()
</script>
