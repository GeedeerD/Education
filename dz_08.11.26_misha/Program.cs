//pervaya
int a = 5;
int b = 10;
unsafe { swap(&a, &b); }
static unsafe void swap(int* a, int* b)
{
    int temp = *a;
    *a = *b;
    *b = temp;
}


//Vtoraya

//int[] numbers = { 3, 7, 1, 9, 4 };

//fixed (int* p = numbers)
//{
// a) вывод всех элементов
//console.write("элементы массива: ");
//for (int i = 0; i < numbers.length; i++)
//{
//console.write(*(p + i) + " ");
//}
//console.writeline();

// b) поиск суммы
//int sum = 0;
//for (int i = 0; i < numbers.length; i++)
//{
//sum += *(p + i);
//}
//console.writeline($"сумма: {sum}");

// c) поиск максимума
//int max = *p; 
//for (int i = 1; i < numbers.length; i++)
//{
//if (*(p + i) > max)
//{
//max = *(p + i);
//}
//}
//console.writeline($"максимум: {max}");
//}


//tratiya

//string text = "программирование";
//char target = 'р';
//int count = 0;

//fixed (char* c = text)
//{
//for (int i = 0; i < text.length; i++)
//{
//if (*(c + i) == target)
//{
//count++;
//}
//}
//

//console.writeline($"буква '{target}' встречается {count} раз(а).");


//otveti na voprosi
//1. p -- указатель, p* -- разыменование указателя

//2. unsafe разрешает использовать арифметику указателей и прямой доступ к памяти в размеченном блоке или методе

//3. без ключевого слова fixed писать int* p = &arr[0]; нельзя, потому что массивы хранятся в управляемой куче, и сборщик мусора (garbage collector) в любой момент может переместить массив на другой адрес памяти для оптимизации, что сделает указатель недействительным.

//4. оператор sizeof(double) вернет 8 байт, а sizeof(char) — 2 байта. тип char в c# занимает 2 байта, так как использует кодировку utf-16 для поддержки широкого спектра символов и алфавитов мира, в отличие от однобайтового

//5. если int* p указывает на адрес 1000, то p + 1 будет указывать на адрес 1004, так как тип int занимает 4 байта. если бы p имел тип double*, то p + 1 указывал бы на адрес 1008, потому что double занимает 8 байт.