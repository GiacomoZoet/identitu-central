<template>
  <table>
    <thead>
      <tr><th>When</th><th>Code</th><th>Name</th><th>Sala</th><th>Type</th></tr>
    </thead>
    <tbody>
      <tr v-for="e in items" :key="e.id">
        <td>{{ new Date(e.fecha).toLocaleString() }}</td>
        <td>{{ e.code }}</td>
        <td>{{ e.name }} {{ e.surname }}</td>
        <td>{{ e.sala }}</td>
        <td>{{ e.tipo }}</td>
      </tr>
    </tbody>
  </table>
</template>

<script setup lang="ts">
export interface Entry {
  id: number; fecha: string; code: string; name: string;
  surname: string; sala: string; tipoDocumento: string; tipo: string;
}
defineProps<{ items: Entry[] }>()
</script>
