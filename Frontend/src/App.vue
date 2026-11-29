<script setup lang="ts">
import { onMounted, ref } from 'vue'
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
    <p v-if="error" class="error" role="alert">{{ error }}</p>

    <template v-if="accounts.length">
      <section class="balances">
        <div v-for="account in accounts" :key="account.id" class="balance">
          <span>{{ account.name }}</span>
          <strong>{{ formatMoney(account.balance) }}</strong>
        </div>
      </section>

      <section class="forms">
        <AmountForm kind="deposit" :accounts="accounts" @done="onOperationDone" />
        <AmountForm kind="withdraw" :accounts="accounts" @done="onOperationDone" />
        <TransferForm :accounts="accounts" @done="onOperationDone" />
      </section>

      <section>
        <h2>
          History for
          <select v-model.number="historyAccountId" aria-label="History account">
            <option v-for="account in accounts" :key="account.id" :value="account.id">{{ account.name }}</option>
          </select>
        </h2>
        <HistoryTable :account-id="historyAccountId" :refresh-key="refreshKey" />
      </section>
    </template>
  </main>
</template>

<style>
body { font-family: system-ui, sans-serif; margin: 0; color: #222; }
main { max-width: 900px; margin: 0 auto; padding: 1rem; }
.balances { display: flex; gap: 1rem; }
.balance { display: flex; flex-direction: column; padding: 1rem; border: 1px solid #ccc; border-radius: 6px; min-width: 10rem; }
.forms { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 1rem; margin: 1.5rem 0; }
form { display: flex; flex-direction: column; gap: 0.5rem; padding: 1rem; border: 1px solid #ccc; border-radius: 6px; }
form h2 { margin: 0; font-size: 1.1rem; }
table { width: 100%; border-collapse: collapse; }
th, td { text-align: left; padding: 0.4rem; border-bottom: 1px solid #eee; }
.number { text-align: right; font-variant-numeric: tabular-nums; }
.error { color: #b00020; margin: 0; }
</style>
