using Xunit;

// Questi test parlano tutti con LA STESSA MariaDB, e ognuno tiene aperta una
// transazione mentre semina divisione, stagione e tour. In parallelo InnoDB
// trova un deadlock ogni tanto — «ogni tanto» è la parola che rende inutile una
// suite: un rosso che si spegne rilanciando insegna a rilanciare, non a
// guardare. Qui si perde qualche secondo e si guadagna un esito che significa
// sempre la stessa cosa.
//
// Vale solo per i test di integrazione: quelli unitari restano paralleli.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
