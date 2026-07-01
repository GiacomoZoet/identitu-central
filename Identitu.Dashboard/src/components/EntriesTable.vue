<template>
  <table class="data-table">
    <thead>
      <tr>
        <th>Fecha</th>
        <th>DNI</th>
        <th>Nombre</th>
        <th>Sala</th>
        <th>Tipo</th>
      </tr>
    </thead>
    <tbody>
      <tr v-for="e in items" :key="e.id">
        <td class="muted">{{ new Date(e.fecha).toLocaleString('es-ES') }}</td>
        <td class="muted">{{ e.code }}</td>
        <td>
          <RouterLink :to="{ name: 'visitor-profile', params: { code: e.code } }" class="name-link">
            {{ e.name }} {{ e.surname }}
          </RouterLink>
        </td>
        <td>{{ e.sala }}</td>
        <td><span class="badge">{{ e.tipo }}</span></td>
      </tr>
      <tr v-if="!items.length">
        <td colspan="5" class="empty-state">
          {{ loading ? 'Cargando entradas…' : 'No hay entradas en este rango.' }}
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
