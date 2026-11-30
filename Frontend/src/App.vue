<script setup lang="ts">
import { onMounted, ref } from 'vue'
import Card from 'primevue/card'
import Message from 'primevue/message'
import Select from 'primevue/select'
import { formatMoney, getAccounts, type Account } from './api'
import AmountForm from './components/AmountForm.vue'
import TransferForm from './components/TransferForm.vue'
import HistoryTable from './components/HistoryTable.vue'

const accounts = ref<Account[]>([])
const historyAccountId = ref(1)
const refreshKey = ref(0)
const error = ref('')

async function loadAccounts() {
  try {
    accounts.value = await getAccounts()
    error.value = ''
  } catch (e) {
    error.value = `Cannot reach the API: ${(e as Error).message}`
  }
}

// After any operation: reload balances and tell the history table to reload.
async function onOperationDone() {
  await loadAccounts()
  refreshKey.value++
}

onMounted(loadAccounts)
</script>

<template>
  <main>
    <h1>ATM</h1>
    <Message v-if="error" severity="error">{{ error }}</Message>

    <template v-if="accounts.length">
      <section class="balances">
        <Card v-for="account in accounts" :key="account.id">
          <template #subtitle>{{ account.name }}</template>
          <template #title>{{ formatMoney(account.balance) }}</template>
        </Card>
      </section>

      <section class="forms">
        <AmountForm kind="deposit" :accounts="accounts" @done="onOperationDone" />
        <AmountForm kind="withdraw" :accounts="accounts" @done="onOperationDone" />
        <TransferForm :accounts="accounts" @done="onOperationDone" />
      </section>

      <Card>
        <template #title>
          <div class="history-title">
            History for
            <Select v-model="historyAccountId" :options="accounts" option-label="name" option-value="id" aria-label="History account" />
          </div>
        </template>
        <template #content>
          <HistoryTable :account-id="historyAccountId" :refresh-key="refreshKey" />
        </template>
      </Card>
    </template>
  </main>
</template>

<style>
body { font-family: system-ui, sans-serif; margin: 0; background: var(--p-surface-100); color: var(--p-text-color); }
/* Aura follows the OS dark mode by default, so the page background must follow it too. */
@media (prefers-color-scheme: dark) { body { background: var(--p-surface-950); } }
main { max-width: 960px; margin: 0 auto; padding: 1rem; display: flex; flex-direction: column; gap: 1rem; }
h1 { margin: 0; }
.balances, .forms { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 1rem; }
.form { display: flex; flex-direction: column; gap: 0.75rem; }
.history-title { display: flex; align-items: center; gap: 0.75rem; flex-wrap: wrap; }
</style>
