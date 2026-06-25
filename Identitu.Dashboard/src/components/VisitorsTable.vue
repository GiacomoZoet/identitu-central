<template>
  <table>
    <thead>
      <tr><th>Code</th><th>Name</th><th>Entries</th><th>First</th><th>Last</th></tr>
    </thead>
    <tbody>
      <tr v-for="v in items" :key="v.code">
        <td>{{ v.code }}</td>
        <td>{{ v.name }} {{ v.surname }}</td>
        <td>{{ v.entryCount }}</td>
        <td>{{ new Date(v.firstSeen).toLocaleString() }}</td>
        <td>{{ new Date(v.lastSeen).toLocaleString() }}</td>
      </tr>
    </tbody>
  </table>
</template>

<script setup lang="ts">
export interface Visitor {
  code: string; name: string; surname: string;
  entryCount: number; firstSeen: string; lastSeen: string;
}
defineProps<{ items: Visitor[] }>()
</script>
